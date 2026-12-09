using System;
using System.Drawing;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Seguimiento de la flota: dónde está cada camión, en qué parte de su ruta va, si puede hacer envíos y
    /// qué puede hacer ahora (avanzar, entregar, desviarse a un almacén para recargar y reanudar la ruta).
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class UcSeguimiento : UserControl, IVistaModulo
    {
        private readonly SistemaLogistico _sistema;
        private readonly Action _alCambiar;

        private readonly DataGridView _tablaFlota = Ui.Tabla("Placa", "Estado", "Posición", "Progreso", "Envíos", "Pedidos");
        private readonly DataGridView _tablaRecorrido = Ui.Tabla("#", "Nodo", "Lugar", "Km", "Acción", "Estado");

        private readonly Label _lblTitulo = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 13f), ForeColor = Ui.Tinta, Margin = new Padding(3, 4, 3, 2) };
        private readonly Label _lblPosicion = new Label { AutoSize = true, Font = Ui.Fuente, ForeColor = Ui.Tinta, Margin = new Padding(3, 2, 3, 2) };
        private readonly Label _lblSiguiente = new Label { AutoSize = true, Font = Ui.Fuente, ForeColor = Ui.TextoSuave, Margin = new Padding(3, 2, 3, 2) };
        private readonly Label _lblEnvios = new Label { AutoSize = true, Font = Ui.FuenteNegrita, Margin = new Padding(3, 2, 3, 2) };
        private readonly Label _lblAvance = Ui.Nota("");
        private readonly BarraProgresoUi _barra = new BarraProgresoUi { Width = 360, Height = 10, Margin = new Padding(6, 8, 6, 2) };
        private readonly ComboBox _cmbAlmacen = Ui.Combo(240);
        private readonly NumericUpDown _numMaximo = Ui.Numero(1, 100_000, 20, ancho: 80);
        private readonly Button _btnAvanzar, _btnEntregar, _btnDesviar, _btnCargar, _btnReanudar;

        private bool _llenando;

        public UcSeguimiento(SistemaLogistico sistema, Action alCambiar)
        {
            _sistema = sistema;
            _alCambiar = alCambiar;
            Dock = DockStyle.Fill;
            BackColor = Ui.Fondo;

            foreach (var a in _sistema.Almacenes()) _cmbAlmacen.Items.Add(a);
            if (_cmbAlmacen.Items.Count > 0) _cmbAlmacen.SelectedIndex = _cmbAlmacen.Items.Count > 1 ? 1 : 0;

            _btnAvanzar = Ui.Boton("Avanzar al siguiente nodo", (_, __) => Accion(Avanzar), principal: true);
            _btnEntregar = Ui.Boton("Entregar aquí", (_, __) => Accion(Entregar));
            _btnDesviar = Ui.Boton("Ir a este almacén", (_, __) => Accion(Desviar));
            _btnCargar = Ui.Boton("Cargar pedidos del almacén", (_, __) => Accion(CargarEnAlmacen));
            _btnReanudar = Ui.Boton("Reanudar ruta", (_, __) => Accion(Reanudar), principal: true);

            _tablaFlota.ConMensajeVacio("No hay vehículos registrados.");
            _tablaRecorrido.ConMensajeVacio("El vehículo no tiene una ruta activa. Despáchalo desde «Almacén y despacho».");
            _tablaFlota.SelectionChanged += (_, __) => { if (!_llenando) MostrarDetalle(); };

            var detalle = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            detalle.Controls.Add(Ui.Fila(_btnCargar, Ui.Etiqueta("Máx.:"), _numMaximo, _btnReanudar));
            detalle.Controls.Add(Ui.Fila(Ui.Etiqueta("Recargar en:"), _cmbAlmacen, _btnDesviar));
            detalle.Controls.Add(Ui.Fila(_btnAvanzar, _btnEntregar));
            detalle.Controls.Add(Ui.Fila(_barra, _lblAvance));
            detalle.Controls.Add(Ui.Fila(_lblEnvios));
            detalle.Controls.Add(Ui.Fila(_lblSiguiente));
            detalle.Controls.Add(Ui.Fila(_lblPosicion));
            detalle.Controls.Add(Ui.Fila(_lblTitulo));

            var derecha = Ui.Dividir(Ui.Grupo("Vehículo seleccionado", detalle, "Posición, ruta y acciones disponibles"),
                                     Ui.Grupo("Recorrido de la ruta", _tablaRecorrido, "Cada nodo por el que pasa el camión, en orden"),
                                     Orientation.Horizontal, 450);
            Controls.Add(Ui.Dividir(Ui.Grupo("Flota en tiempo real", _tablaFlota, "Estado, posición y si cada camión puede hacer envíos"),
                                    derecha, Orientation.Vertical, 640));
        }

        private string? PlacaSeleccionada => _tablaFlota.CurrentRow?.Cells[0].Value?.ToString();

        private void Accion(Action accion) => Ui.Ejecutar(this, () => { accion(); _alCambiar(); });

        private static string Lugar(NodoDistribucion n) => $"{n.Id} · {n.Nombre}";

        private string Posicion(Vehiculo v)
        {
            if (v.NodoActualId.Length == 0) return "Sin ubicación";
            var nodo = _sistema.Ruteo.ExisteNodo(v.NodoActualId) ? Lugar(_sistema.Ruteo.ObtenerNodo(v.NodoActualId)) : v.NodoActualId;
            return v.Estado == EstadoVehiculo.EnReparacion ? "Taller · " + nodo : v.EnRecarga ? "Recargando · " + nodo : nodo;
        }

        public void Refrescar()
        {
            string? anterior = PlacaSeleccionada;
            _llenando = true;
            _tablaFlota.Rows.Clear();
            int fila = 0, seleccion = 0;
            foreach (var v in _sistema.Flota.Vehiculos)
            {
                string progreso = "—";
                if (_sistema.ObtenerSeguimiento(v.Placa, out var seg))
                    progreso = $"Nodo {seg.Indice + 1} de {seg.TotalNodos} · {seg.PorcentajeAvance:0}%";
                var envios = _sistema.EvaluarEnvios(v.Placa);
                _tablaFlota.Rows.Add(v.Placa, v.Estado.ToString(), Posicion(v), progreso,
                                     envios.Acepta ? "Acepta" : "No acepta", v.CantidadPedidos);
                _tablaFlota.Rows[fila].Cells["Envíos"].ToolTipText = envios.Motivo;
                if (v.Placa == anterior) seleccion = fila;
                fila++;
            }
            if (_tablaFlota.Rows.Count > 0)
            {
                _tablaFlota.ClearSelection();
                _tablaFlota.CurrentCell = _tablaFlota.Rows[seleccion].Cells[0];
                _tablaFlota.Rows[seleccion].Selected = true;
            }
            _llenando = false;
            MostrarDetalle();
        }

        private void MostrarDetalle()
        {
            _tablaRecorrido.Rows.Clear();
            string? placa = PlacaSeleccionada;
            if (placa == null) { _lblTitulo.Text = "Selecciona un vehículo"; return; }
            var v = _sistema.ObtenerVehiculo(placa);
            var envios = _sistema.EvaluarEnvios(placa);
            bool tieneSeg = _sistema.ObtenerSeguimiento(placa, out var seg);

            _lblTitulo.Text = $"{v.Placa} · {v.Descripcion}";
            _lblPosicion.Text = "Posición: " + Posicion(v) + "   ·   Estado: " + v.Estado;
            _lblEnvios.Text = (envios.Acepta ? "✔ Puede hacer envíos. " : "✖ No puede hacer envíos. ") + envios.Motivo;
            _lblEnvios.ForeColor = envios.Acepta ? Ui.Exito : Ui.Alerta;

            if (tieneSeg)
            {
                var sig = seg.NodoSiguiente;
                string fase = seg.Fase == FaseRecorrido.HaciaAlmacen ? $"Desviado hacia {seg.AlmacenDeRecarga} para recargar"
                            : seg.Fase == FaseRecorrido.RecargandoEnAlmacen ? $"Recargando en {seg.AlmacenDeRecarga}" : "En reparto";
                _lblSiguiente.Text = fase + (sig == null ? ". Está en el último nodo de la ruta." : $". Siguiente: {Lugar(sig)} ({seg.Ruta.Tramos[seg.Indice].DistanciaKm:0.0} km).");
                _barra.Maximum = 1000;
                _barra.Value = (int)Math.Round(seg.PorcentajeAvance * 10);
                _lblAvance.Text = $"{seg.KmRecorridos:0.0} km de {seg.Ruta.DistanciaTotalKm:0.0} km";
            }
            else
            {
                _lblSiguiente.Text = v.Estado == EstadoVehiculo.EnRuta ? "En ruta sin recorrido registrado." : "Sin ruta activa.";
                _barra.Maximum = 100; _barra.Value = 0;
                _lblAvance.Text = "";
            }

            _btnAvanzar.Enabled = tieneSeg && seg!.Fase != FaseRecorrido.RecargandoEnAlmacen && !seg.EnElFinal;
            _btnEntregar.Enabled = v.Estado == EstadoVehiculo.EnRuta && HayParaEntregarAqui(v);
            _btnDesviar.Enabled = tieneSeg && seg!.Fase == FaseRecorrido.Reparto;
            _btnCargar.Enabled = v.EnRecarga;
            _btnReanudar.Enabled = v.EnRecarga;

            if (!tieneSeg) return;
            for (int i = 0; i < seg.TotalNodos; i++)
            {
                var n = seg.Ruta.Paradas[i];
                double km = i == 0 ? 0 : seg.Ruta.Tramos[i - 1].AcumuladoKm;
                int paquetes = 0;
                foreach (var p in v.Pedidos) if (p.Estado == EstadoPedido.EnRuta && p.Paquete.NodoDestinoId == n.Id) paquetes++;
                string accion = i == 0 ? "Salida" : paquetes > 0 && seg.Fase == FaseRecorrido.Reparto ? $"Entregar {paquetes} paquete(s)"
                              : i == seg.TotalNodos - 1 ? (seg.Fase == FaseRecorrido.Reparto ? "Fin de ruta" : "Almacén de recarga") : "Paso";
                string estado = i < seg.Indice ? "Recorrido" : i == seg.Indice ? "Aquí" : "Pendiente";
                _tablaRecorrido.Rows.Add(i + 1, n.Id, n.Nombre, km.ToString("0.0"), accion, estado);
            }
            if (seg.Indice < _tablaRecorrido.Rows.Count)
            {
                _tablaRecorrido.ClearSelection();
                _tablaRecorrido.FirstDisplayedScrollingRowIndex = Math.Max(0, seg.Indice - 2);
            }
        }

        private static bool HayParaEntregarAqui(Vehiculo v)
        {
            foreach (var p in v.Pedidos)
                if (p.Estado == EstadoPedido.EnRuta && p.Paquete.NodoDestinoId == v.NodoActualId) return true;
            return false;
        }

        private void Avanzar()
        {
            var nodo = _sistema.AvanzarVehiculo(PlacaSeleccionada!);
            Ui.Informar(this, $"{PlacaSeleccionada} llegó a {Lugar(nodo)}.", TipoToast.Info);
        }

        private void Entregar()
        {
            int n = _sistema.EntregarEnNodoActual(PlacaSeleccionada!);
            Ui.Informar(this, $"Se entregaron {n} paquete(s).", TipoToast.Exito);
        }

        private void Desviar()
        {
            var almacen = (NodoDistribucion)_cmbAlmacen.SelectedItem!;
            var hoja = _sistema.DesviarAAlmacen(PlacaSeleccionada!, almacen.Id);
            Ui.Informar(this, hoja.Paradas.Cantidad <= 1 ? $"{PlacaSeleccionada} ya está en {almacen.Id}: puede recargar."
                                                         : $"{PlacaSeleccionada} se dirige a {almacen.Id} ({hoja.DistanciaTotalKm:0.0} km).", TipoToast.Info);
        }

        private void CargarEnAlmacen()
        {
            var cargados = _sistema.CargarEnRecarga(PlacaSeleccionada!, (int)_numMaximo.Value, out int sinCapacidad);
            Ui.Informar(this, cargados.Cantidad == 0
                ? "No había pedidos de este almacén que quepan en el camión. Procesa el buffer en «Almacén y despacho»."
                : $"Se cargaron {cargados.Cantidad} pedido(s)" + (sinCapacidad > 0 ? $"; {sinCapacidad} no cupieron." : "."),
                cargados.Cantidad == 0 ? TipoToast.Info : TipoToast.Exito);
        }

        private void Reanudar()
        {
            var hoja = _sistema.ReanudarRuta(PlacaSeleccionada!);
            Ui.Informar(this, $"{PlacaSeleccionada} reanuda su ruta ({hoja.DistanciaTotalKm:0.0} km, {hoja.PuntosEntrega.Cantidad} entrega(s)).", TipoToast.Exito);
        }
    }
}
