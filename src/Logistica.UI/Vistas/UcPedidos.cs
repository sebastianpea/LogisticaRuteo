using System;
using System.Diagnostics;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Pestaña "Pedidos y catálogo": alta de pedidos, búsqueda por guía con los tres métodos
    /// (Tabla Hash, ABB, secuencial) mostrando su traza, y listado ordenado con el recorrido in-orden del ABB.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcPedidos : UserControl, IVistaModulo
    {
        private readonly SistemaLogistico _sistema;
        private readonly Action _alCambiar;

        private readonly ComboBox _cmbCliente = Ui.Combo(260);
        private readonly ComboBox _cmbDestino = Ui.Combo(260);
        private readonly ComboBox _cmbServicio = Ui.Combo(140);
        private readonly NumericUpDown _numPeso = Ui.Numero(0.1m, 70, 2.5m, 2);
        private readonly NumericUpDown _numLargo = Ui.Numero(1, 300, 30, 1);
        private readonly NumericUpDown _numAncho = Ui.Numero(1, 300, 20, 1);
        private readonly NumericUpDown _numAlto = Ui.Numero(1, 300, 15, 1);
        private readonly TextBox _txtDescripcion = Ui.Texto(260);
        private readonly NumericUpDown _numAleatorios = Ui.Numero(1, 100_000, 100);

        private readonly TextBox _txtGuia = Ui.Texto(160);
        private readonly TextBox _txtResultado = Ui.Texto(300, multilinea: true);
        private readonly Label _lblEstadisticas = Ui.Etiqueta("");
        private readonly DataGridView _tabla = Ui.Tabla("Guía", "Cliente", "Servicio", "Estado", "Peso kg", "CP destino", "Vehículo");

        public UcPedidos(SistemaLogistico sistema, Action alCambiar)
        {
            _sistema = sistema;
            _alCambiar = alCambiar;
            Dock = DockStyle.Fill;
            Padding = new Padding(8);

            foreach (var c in _sistema.Clientes) _cmbCliente.Items.Add(c);
            foreach (var n in _sistema.Ruteo.Nodos()) if (n.Tipo == TipoNodo.Domicilio) _cmbDestino.Items.Add(n);
            _cmbServicio.Items.AddRange(new object[] { TipoServicio.Estandar, TipoServicio.Express });
            _cmbCliente.SelectedIndex = 0;
            _cmbDestino.SelectedIndex = 0;
            _cmbServicio.SelectedIndex = 0;
            _txtDescripcion.Text = "Ropa";

            var captura = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var botonesAlta = Ui.Fila(
                Ui.Boton("Registrar pedido", (_, __) => Ui.Ejecutar(this, Registrar), principal: true),
                Ui.Etiqueta("   Aleatorios:"), _numAleatorios,
                Ui.Boton("Generar", (_, __) => Ui.Ejecutar(this, GenerarAleatorios)));
            var formulario = Ui.Formulario(
                ("Cliente", _cmbCliente), ("Destino", _cmbDestino), ("Servicio", _cmbServicio),
                ("Peso (kg)", _numPeso), ("Largo (cm)", _numLargo), ("Ancho (cm)", _numAncho),
                ("Alto (cm)", _numAlto), ("Descripción", _txtDescripcion));
            captura.Controls.Add(botonesAlta);
            captura.Controls.Add(formulario);

            var busqueda = new Panel { Dock = DockStyle.Fill };
            _txtResultado.Dock = DockStyle.Fill;
            busqueda.Controls.Add(_txtResultado);
            busqueda.Controls.Add(Ui.Fila(
                Ui.Etiqueta("Guía:"), _txtGuia,
                Ui.Boton("Tabla Hash", (_, __) => Ui.Ejecutar(this, () => Buscar(MetodoBusqueda.Hash)), principal: true),
                Ui.Boton("ABB", (_, __) => Ui.Ejecutar(this, () => Buscar(MetodoBusqueda.Arbol))),
                Ui.Boton("Secuencial", (_, __) => Ui.Ejecutar(this, () => Buscar(MetodoBusqueda.Secuencial)))));

            var izquierda = Ui.Dividir(Ui.Grupo("Nuevo pedido", captura), Ui.Grupo("Rastreo por número de guía", busqueda),
                                       Orientation.Horizontal, 330);

            var listado = new Panel { Dock = DockStyle.Fill };
            listado.Controls.Add(_tabla);
            listado.Controls.Add(Ui.Fila(
                Ui.Boton("Cancelar seleccionado", (_, __) => Ui.Ejecutar(this, CancelarSeleccionado)),
                Ui.Boton("Guardar JSON…", (_, __) => Ui.Ejecutar(this, Guardar)),
                Ui.Boton("Cargar JSON…", (_, __) => Ui.Ejecutar(this, Cargar)),
                _lblEstadisticas));
            _tabla.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex >= 0) _txtGuia.Text = _tabla.Rows[e.RowIndex].Cells[0].Value?.ToString();
            };

            Controls.Add(Ui.Dividir(izquierda, Ui.Grupo("Catálogo (recorrido in-orden del ABB → ordenado por guía)", listado),
                                    Orientation.Vertical, 470));
        }

        private enum MetodoBusqueda { Hash, Arbol, Secuencial }

        private void Registrar()
        {
            var cliente = (Cliente)_cmbCliente.SelectedItem!;
            var destino = (NodoDistribucion)_cmbDestino.SelectedItem!;
            var pedido = _sistema.RegistrarPedido(cliente.Id, (double)_numPeso.Value, (double)_numLargo.Value,
                (double)_numAncho.Value, (double)_numAlto.Value, _txtDescripcion.Text, destino.Id,
                (TipoServicio)_cmbServicio.SelectedItem!);
            _txtGuia.Text = pedido.Id;
            _txtResultado.Text = $"Pedido registrado: {pedido.Id}{Environment.NewLine}Quedó en el buffer de recepción (estado Recibido).";
            _alCambiar();
        }

        private void GenerarAleatorios()
        {
            var reloj = Stopwatch.StartNew();
            var creados = _sistema.GenerarPedidosAleatorios((int)_numAleatorios.Value, Environment.TickCount);
            _txtResultado.Text = $"Se registraron {creados.Cantidad:N0} pedidos en {reloj.ElapsedMilliseconds} ms.";
            _alCambiar();
        }

        private void Buscar(MetodoBusqueda metodo)
        {
            string guia = _txtGuia.Text.Trim().ToUpperInvariant();
            if (guia.Length == 0) throw new ArgumentException("Escribe un número de guía (por ejemplo CZL-000001-7).");
            var cat = _sistema.Catalogo;
            var reloj = Stopwatch.StartNew();
            bool encontrado;
            Pedido pedido;
            string traza;

            switch (metodo)
            {
                case MetodoBusqueda.Hash:
                    encontrado = cat.IndiceHash.BuscarConTraza(guia, out pedido, out int cubeta, out int comparaciones);
                    reloj.Stop();
                    traza = $"Tabla Hash · FNV-1a → cubeta {cubeta} de {cat.IndiceHash.Capacidad}, {comparaciones} comparación(es) en la cadena.";
                    break;
                case MetodoBusqueda.Arbol:
                    var camino = new ArregloDinamico<string>();
                    encontrado = cat.IndiceArbol.BuscarConTraza(guia, out pedido, camino);
                    reloj.Stop();
                    traza = $"ABB (AVL) · {camino.Cantidad} nodos visitados (altura {cat.IndiceArbol.Altura}):{Environment.NewLine}  "
                            + string.Join(" → ", camino);
                    break;
                default:
                    var todos = cat.TodosEnOrdenDeRegistro();
                    int indice = Algoritmos.Busquedas.Secuencial(todos, p => p.Id == guia);
                    reloj.Stop();
                    encontrado = indice >= 0;
                    pedido = encontrado ? todos[indice] : null!;
                    traza = $"Secuencial · {(encontrado ? indice + 1 : todos.Length):N0} comparaciones de {todos.Length:N0} pedidos.";
                    break;
            }

            string nl = Environment.NewLine;
            _txtResultado.Text = traza + nl + $"Tiempo: {reloj.Elapsed.TotalMilliseconds:0.####} ms" + nl + nl +
                (encontrado
                    ? $"Guía: {pedido.Id}{nl}Cliente: {pedido.Cliente.Nombre}{nl}Servicio: {pedido.Servicio}{nl}" +
                      $"Estado: {pedido.Estado}{nl}Peso: {pedido.Paquete.PesoKg:0.##} kg (volumétrico {pedido.Paquete.PesoVolumetricoKg:0.##} kg){nl}" +
                      $"Destino: {pedido.Paquete.NodoDestinoId} · CP {pedido.Paquete.CodigoPostalDestino}{nl}" +
                      $"Vehículo: {pedido.PlacaVehiculo ?? "—"}"
                    : "No existe un pedido con esa guía.");
        }

        private void CancelarSeleccionado()
        {
            if (_tabla.CurrentRow == null) throw new InvalidOperationException("Selecciona un pedido de la tabla.");
            string guia = _tabla.CurrentRow.Cells[0].Value!.ToString()!;
            _sistema.CancelarPedido(guia);
            _alCambiar();
        }

        private void Guardar()
        {
            using var dialogo = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "pedidos.json" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            ServicioPersistencia.Guardar(_sistema, dialogo.FileName);
            MessageBox.Show(this, $"Se guardaron {_sistema.Catalogo.Cantidad:N0} pedidos.", "Guardado");
        }

        private void Cargar()
        {
            using var dialogo = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            var (importados, omitidos) = ServicioPersistencia.Cargar(_sistema, dialogo.FileName);
            MessageBox.Show(this, $"Importados: {importados:N0} · Omitidos: {omitidos:N0}", "Carga terminada");
            _alCambiar();
        }

        public void Refrescar()
        {
            var cat = _sistema.Catalogo;
            _lblEstadisticas.Text =
                $"   {cat.Cantidad:N0} pedidos · Hash: α = {cat.IndiceHash.FactorCarga:0.00}, colisiones {cat.IndiceHash.Colisiones:N0}, " +
                $"cadena máx. {cat.IndiceHash.LongitudMaximaCadena()} · ABB: altura {cat.IndiceArbol.Altura}, rotaciones {cat.IndiceArbol.Rotaciones:N0}";

            const int maximoFilas = 2_000; // la tabla muestra los primeros para que la interfaz no se trabe con 100k
            var ordenados = cat.ListarOrdenados();
            _tabla.SuspendLayout();
            _tabla.Rows.Clear();
            for (int i = 0; i < ordenados.Cantidad && i < maximoFilas; i++)
            {
                var p = ordenados[i];
                int fila = _tabla.Rows.Add(p.Id, p.Cliente.Nombre, p.Servicio, p.Estado, p.Paquete.PesoKg.ToString("0.##"),
                                           p.Paquete.CodigoPostalDestino, p.PlacaVehiculo ?? "—");
                if (p.EsExpress) _tabla.Rows[fila].Cells[2].Style.ForeColor = Ui.Acento;
            }
            _tabla.ResumeLayout();
        }
    }
}
