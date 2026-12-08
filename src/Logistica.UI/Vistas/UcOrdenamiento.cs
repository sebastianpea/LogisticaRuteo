using System;
using System.Diagnostics;
using System.Windows.Forms;
using Logistica.Algoritmos;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Pestaña "Ordenar lotes": clasifica un lote masivo de paquetes por peso, código postal o urgencia
    /// con el algoritmo elegido y muestra tiempo y número de comparaciones.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcOrdenamiento : UserControl, IVistaModulo
    {
        private readonly NumericUpDown _numN = Ui.Numero(10, 200_000, 10_000, ancho: 110);
        private readonly ComboBox _cmbCriterio = Ui.Combo(150);
        private readonly ComboBox _cmbAlgoritmo = Ui.Combo(150);
        private readonly Label _lblResultado = Ui.Etiqueta("");
        private readonly DataGridView _tabla = Ui.Tabla("#", "Guía", "Peso kg", "CP destino", "Servicio");
        private readonly DataGridView _tablaComparacion = Ui.Tabla("Algoritmo", "Complejidad", "Tiempo (ms)", "Comparaciones", "n·log2(n)");

        private readonly SistemaLogistico _sistema;
        private readonly ComboBox _cmbOrigen = Ui.Combo(220);
        private readonly ComboBox _cmbDestino = Ui.Combo(240);
        private readonly DataGridView _tablaRuta = Ui.Tabla("Parada", "Guía", "Destino", "Servicio", "Peso kg", "Volumen cm³");

        public UcOrdenamiento(SistemaLogistico sistema)
        {
            _sistema = sistema;
            Dock = DockStyle.Fill;
            foreach (var a in _sistema.Almacenes()) _cmbOrigen.Items.Add(a);
            if (_cmbOrigen.Items.Count > 0) _cmbOrigen.SelectedIndex = 0;
            foreach (var n in _sistema.Ruteo.Nodos()) if (n.Tipo == TipoNodo.Domicilio) _cmbDestino.Items.Add(n);
            if (_cmbDestino.Items.Count > 0) _cmbDestino.SelectedIndex = Math.Min(9, _cmbDestino.Items.Count - 1);
            foreach (CriterioOrden c in Enum.GetValues(typeof(CriterioOrden))) _cmbCriterio.Items.Add(c);
            foreach (AlgoritmoOrdenamiento a in Enum.GetValues(typeof(AlgoritmoOrdenamiento))) _cmbAlgoritmo.Items.Add(a);
            _cmbCriterio.SelectedIndex = 0;
            _cmbAlgoritmo.SelectedIndex = 0;

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(Ui.Dividir(Ui.Grupo("Primeros 500 paquetes del lote ordenado", _tabla),
                                          Ui.Grupo("Comparación de los cuatro algoritmos con el mismo lote", _tablaComparacion),
                                          Orientation.Vertical, 620));
            panel.Controls.Add(Ui.Fila(_lblResultado));
            panel.Controls.Add(Ui.Barra(Ui.Fila(
                Ui.Etiqueta("Tamaño del lote:"), _numN, Ui.Etiqueta("Criterio:"), _cmbCriterio, Ui.Etiqueta("Algoritmo:"), _cmbAlgoritmo,
                Ui.Boton("Generar y ordenar", (_, __) => Ui.Ejecutar(this, Ordenar), principal: true),
                Ui.Boton("Comparar los cuatro", (_, __) => Ui.Ejecutar(this, Comparar)))));
            var rutaPanel = new Panel { Dock = DockStyle.Fill };
            rutaPanel.Controls.Add(_tablaRuta);
            rutaPanel.Controls.Add(Ui.Fila(Ui.Etiqueta("Origen:"), _cmbOrigen, Ui.Etiqueta("Destino final:"), _cmbDestino,
                Ui.Boton("Ordenar pedidos del origen para la ruta", (_, __) => Ui.Ejecutar(this, OrdenarPorRuta), principal: true)));
            Controls.Add(Ui.Dividir(panel, Ui.Grupo("Orden de carga y descarga para una ruta A → D (incluye paquetes para las paradas B, C, D)", rutaPanel),
                                    Orientation.Horizontal, 360));
        }

        /// <summary>
        /// Toma los pedidos activos del almacén elegido cuyo destino está sobre la ruta más corta origen → destino
        /// y los ordena según el orden de las paradas (primero lo que se entrega primero).
        /// </summary>
        private void OrdenarPorRuta()
        {
            var origen = (NodoDistribucion)(_cmbOrigen.SelectedItem ?? throw new InvalidOperationException("Elige un origen."));
            var destino = (NodoDistribucion)(_cmbDestino.SelectedItem ?? throw new InvalidOperationException("Elige un destino."));
            var filtro = ServicioFiltros.PorRuta(_sistema.Ruteo, origen.Id, destino.Id);
            var delOrigen = ServicioFiltros.PorOrigen(origen.Id);
            var candidatos = new ArregloDinamico<Pedido>();
            foreach (var p in _sistema.Catalogo.TodosEnOrdenDeRegistro())
                if (!p.EstaCerrado && delOrigen(p) && filtro(p)) candidatos.Agregar(p);
            var lote = candidatos.ACopiaArreglo();
            SelectorOrdenamiento.Ordenar(AlgoritmoOrdenamiento.MergeSort, lote, ServicioFiltros.OrdenDeRuta(_sistema.Ruteo, origen.Id, destino.Id));
            _tablaRuta.Rows.Clear();
            for (int i = 0; i < lote.Length; i++)
            {
                var p = lote[i];
                _tablaRuta.Rows.Add(i + 1, p.Id, p.Paquete.NodoDestinoId, p.Servicio, p.Paquete.PesoKg.ToString("N2"), p.Paquete.VolumenCm3.ToString("N0"));
            }
            _lblResultado.Text = lote.Length == 0
                ? $"Ningún pedido activo de {origen.Nombre} tiene destino sobre la ruta hacia {destino.Id}."
                : $"{lote.Length} pedido(s) de {origen.Nombre} caen sobre la ruta hacia {destino.Id}; se listan en el orden de las paradas (MergeSort estable).";
        }

        private Pedido[] GenerarLote() => GeneradorDatos.GenerarPedidosMasivos((int)_numN.Value, semilla: 2026);

        private void Ordenar()
        {
            var lote = GenerarLote();
            var criterio = (CriterioOrden)_cmbCriterio.SelectedItem!;
            var algoritmo = (AlgoritmoOrdenamiento)_cmbAlgoritmo.SelectedItem!;
            AdvertirSiEsLento(algoritmo, lote.Length);

            long comparaciones = 0;
            var comparar = BancoPruebas.Comparador(criterio);
            var reloj = Stopwatch.StartNew();
            SelectorOrdenamiento.Ordenar(algoritmo, lote, (a, b) => { comparaciones++; return comparar(a, b); });
            reloj.Stop();

            _lblResultado.Text = $"{algoritmo} ordenó {lote.Length:N0} paquetes por {criterio} en {reloj.Elapsed.TotalMilliseconds:N2} ms " +
                                 $"con {comparaciones:N0} comparaciones · ¿Ordenado? {(Ordenamientos.EstaOrdenado(lote, comparar) ? "sí" : "NO")}";
            _tabla.SuspendLayout();
            _tabla.Rows.Clear();
            for (int i = 0; i < lote.Length && i < 500; i++)
            {
                var p = lote[i];
                _tabla.Rows.Add(i + 1, p.Id, p.Paquete.PesoKg.ToString("0.00"), p.Paquete.CodigoPostalDestino, p.Servicio);
            }
            _tabla.ResumeLayout();
        }

        private void Comparar()
        {
            var original = GenerarLote();
            var criterio = (CriterioOrden)_cmbCriterio.SelectedItem!;
            var comparar = BancoPruebas.Comparador(criterio);
            int n = original.Length;
            _tablaComparacion.Rows.Clear();
            foreach (AlgoritmoOrdenamiento algoritmo in Enum.GetValues(typeof(AlgoritmoOrdenamiento)))
            {
                if (algoritmo == AlgoritmoOrdenamiento.Insercion && n > 50_000)
                {
                    _tablaComparacion.Rows.Add(algoritmo, "O(n²)", "omitido (n > 50,000)", "≈ " + ((double)n * n / 4).ToString("N0"), "");
                    continue;
                }
                var copia = (Pedido[])original.Clone();
                long comparaciones = 0;
                var reloj = Stopwatch.StartNew();
                SelectorOrdenamiento.Ordenar(algoritmo, copia, (a, b) => { comparaciones++; return comparar(a, b); });
                reloj.Stop();
                _tablaComparacion.Rows.Add(algoritmo, SelectorOrdenamiento.ComplejidadTeorica(algoritmo),
                                           reloj.Elapsed.TotalMilliseconds.ToString("N2"), comparaciones.ToString("N0"),
                                           (n * Math.Log2(n)).ToString("N0"));
            }
        }

        private void AdvertirSiEsLento(AlgoritmoOrdenamiento algoritmo, int n)
        {
            if (algoritmo != AlgoritmoOrdenamiento.Insercion || n <= 50_000) return;
            var r = MessageBox.Show(this, $"Inserción es O(n²): con {n:N0} elementos puede tardar varios segundos. ¿Continuar?",
                                    "Algoritmo cuadrático", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) throw new InvalidOperationException("Ordenamiento cancelado por el usuario.");
        }

        public void Refrescar() { }
    }
}
