using System;
using System.Text;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Pestaña "Almacén y despacho": buffer de recepción (FIFO), cola de prioridad (montículo),
    /// asignación de carga a la flota y salida a ruta con la hoja de ruta del transportista.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcDespacho : UserControl, IVistaModulo
    {
        private readonly SistemaLogistico _sistema;
        private readonly Action _alCambiar;

        private readonly ListBox _lstBuffer = new ListBox { Font = Ui.FuenteMono, IntegralHeight = false };
        private readonly Label _lblBuffer = Ui.Etiqueta("");
        private readonly DataGridView _tablaCola = Ui.Tabla("#", "Guía", "Servicio", "Registro", "Peso kg");
        private readonly DataGridView _tablaFlota = Ui.Tabla("Placa", "Vehículo", "Carga kg", "Capacidad kg", "Ocupación", "Pedidos");
        private readonly ListBox _lstPedidosVehiculo = new ListBox { Font = Ui.FuenteMono, IntegralHeight = false };
        private readonly TextBox _txtHoja = Ui.Texto(300, multilinea: true);
        private readonly NumericUpDown _numMaximo = Ui.Numero(1, 100_000, 20);

        public UcDespacho(SistemaLogistico sistema, Action alCambiar)
        {
            _sistema = sistema;
            _alCambiar = alCambiar;
            Dock = DockStyle.Fill;
            Padding = new Padding(8);

            var panelBuffer = new Panel { Dock = DockStyle.Fill };
            _lstBuffer.Dock = DockStyle.Fill;
            panelBuffer.Controls.Add(_lstBuffer);
            panelBuffer.Controls.Add(Ui.Fila(Ui.Boton("Procesar buffer → cola", (_, __) => Ui.Ejecutar(this, Procesar), principal: true), _lblBuffer));

            var panelCola = new Panel { Dock = DockStyle.Fill };
            panelCola.Controls.Add(_tablaCola);
            panelCola.Controls.Add(Ui.Fila(Ui.Etiqueta("Máx. a asignar:"), _numMaximo,
                Ui.Boton("Asignar carga a vehículos", (_, __) => Ui.Ejecutar(this, Asignar), principal: true)));

            var panelFlota = new Panel { Dock = DockStyle.Fill };
            panelFlota.Controls.Add(_tablaFlota);
            panelFlota.Controls.Add(Ui.Fila(
                Ui.Boton("Despachar vehículo seleccionado", (_, __) => Ui.Ejecutar(this, Despachar), principal: true),
                Ui.Boton("Confirmar entrega del pedido seleccionado", (_, __) => Ui.Ejecutar(this, ConfirmarEntrega))));
            _tablaFlota.SelectionChanged += (_, __) => MostrarPedidosDelVehiculo();

            var panelRuta = new Panel { Dock = DockStyle.Fill };
            _txtHoja.Dock = DockStyle.Fill;
            _lstPedidosVehiculo.Dock = DockStyle.Top;
            _lstPedidosVehiculo.Height = 120;
            panelRuta.Controls.Add(_txtHoja);
            panelRuta.Controls.Add(_lstPedidosVehiculo);

            var arriba = Ui.Dividir(Ui.Grupo("1. Buffer de recepción (cola FIFO)", panelBuffer),
                                    Ui.Grupo("2. Cola de prioridad (montículo binario): orden de salida", panelCola),
                                    Orientation.Vertical, 430);
            var abajo = Ui.Dividir(Ui.Grupo("3. Flota", panelFlota),
                                   Ui.Grupo("4. Pedidos del vehículo y hoja de ruta", panelRuta),
                                   Orientation.Vertical, 640);
            Controls.Add(Ui.Dividir(arriba, abajo, Orientation.Horizontal, 300));
        }

        private void Procesar()
        {
            int movidos = _sistema.ProcesarRecepcion();
            _txtHoja.Text = $"{movidos} pedidos pasaron del buffer a la cola de prioridad.";
            _alCambiar();
        }

        private void Asignar()
        {
            var asignaciones = _sistema.AsignarCarga((int)_numMaximo.Value, out int sinCapacidad);
            var sb = new StringBuilder($"Asignados: {asignaciones.Cantidad}");
            if (sinCapacidad > 0) sb.Append($" · Sin capacidad (regresan a la cola): {sinCapacidad}");
            sb.AppendLine();
            foreach (var a in asignaciones) sb.AppendLine($"  {a.Pedido.Id} [{a.Pedido.Servicio}] → {a.Vehiculo.Placa}");
            _txtHoja.Text = sb.ToString();
            _alCambiar();
        }

        private void Despachar()
        {
            var vehiculo = VehiculoSeleccionado() ?? throw new InvalidOperationException("Selecciona un vehículo de la flota.");
            var hoja = _sistema.DespacharVehiculo(vehiculo.Placa);
            _txtHoja.Text = FormatearHoja(vehiculo.Placa, hoja);
            _alCambiar();
        }

        private void ConfirmarEntrega()
        {
            if (_lstPedidosVehiculo.SelectedItem is not Pedido pedido)
                throw new InvalidOperationException("Selecciona un pedido del vehículo (lista de arriba a la derecha).");
            _sistema.ConfirmarEntrega(pedido.Id);
            _alCambiar();
        }

        public static string FormatearHoja(string placa, HojaDeRuta hoja)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"HOJA DE RUTA · {placa}");
            sb.AppendLine($"Salida: {hoja.Origen.Nombre}");
            sb.AppendLine($"Distancia total: {hoja.DistanciaTotalKm:0.0} km · Tiempo estimado: {hoja.TiempoEstimadoMin:0} min (30 km/h)");
            sb.AppendLine(new string('-', 60));
            int n = 1;
            foreach (var t in hoja.Tramos)
            {
                bool entrega = hoja.PuntosEntrega.BuscarIndice(x => x.Id == t.Hasta.Id) >= 0;
                sb.AppendLine($"{n++,2}. {t.Desde.Id,-7} → {t.Hasta.Id,-7} {t.DistanciaKm,5:0.0} km  (acum. {t.AcumuladoKm,5:0.0}){(entrega ? "  ★ ENTREGA" : "")}");
            }
            if (!hoja.NoAlcanzables.EstaVacio)
            {
                sb.AppendLine(new string('-', 60));
                sb.Append("Sin camino en la red (se quedan en el vehículo): ");
                foreach (var x in hoja.NoAlcanzables) sb.Append(x.Nombre).Append("  ");
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private Vehiculo? VehiculoSeleccionado()
        {
            if (_tablaFlota.CurrentRow == null) return null;
            return _sistema.Flota.Buscar(_tablaFlota.CurrentRow.Cells[0].Value?.ToString() ?? "");
        }

        private void MostrarPedidosDelVehiculo()
        {
            _lstPedidosVehiculo.Items.Clear();
            var v = VehiculoSeleccionado();
            if (v == null) return;
            foreach (var p in v.Pedidos) _lstPedidosVehiculo.Items.Add(p);
            if (_sistema.ObtenerRutaActiva(v.Placa, out var hoja) && _txtHoja.Text.Length == 0)
                _txtHoja.Text = FormatearHoja(v.Placa, hoja);
        }

        public void Refrescar()
        {
            var buffer = _sistema.Despacho.ContenidoBuffer();
            _lstBuffer.BeginUpdate();
            _lstBuffer.Items.Clear();
            foreach (var p in buffer) _lstBuffer.Items.Add(p);
            _lstBuffer.EndUpdate();
            string tipo = _sistema.Despacho.Buffer is ColaCircular<Pedido> cc
                ? $"Estático (cola circular, capacidad {cc.Capacidad})"
                : "Dinámico (cola enlazada)";
            _lblBuffer.Text = $"  {buffer.Length} en espera · {tipo}";

            const int maximoFilas = 1_000;
            var cola = _sistema.Despacho.ColaEnOrdenDeSalida();
            _tablaCola.SuspendLayout();
            _tablaCola.Rows.Clear();
            for (int i = 0; i < cola.Length && i < maximoFilas; i++)
            {
                var p = cola[i];
                int fila = _tablaCola.Rows.Add(i + 1, p.Id, p.Servicio, p.FechaRegistro.ToString("dd/MM HH:mm:ss"), p.Paquete.PesoKg.ToString("0.##"));
                if (p.EsExpress) _tablaCola.Rows[fila].Cells[2].Style.ForeColor = Ui.Acento;
            }
            _tablaCola.ResumeLayout();

            string? seleccion = _tablaFlota.CurrentRow?.Cells[0].Value?.ToString();
            _tablaFlota.Rows.Clear();
            foreach (var v in _sistema.Flota.Vehiculos)
            {
                int fila = _tablaFlota.Rows.Add(v.Placa, v.Descripcion, v.CargaKg.ToString("0.#"), v.CapacidadKg.ToString("N0"),
                                                $"{v.PorcentajeOcupacion:0}%", v.CantidadPedidos);
                if (v.Placa == seleccion) _tablaFlota.CurrentCell = _tablaFlota.Rows[fila].Cells[0];
            }
            MostrarPedidosDelVehiculo();
        }
    }
}
