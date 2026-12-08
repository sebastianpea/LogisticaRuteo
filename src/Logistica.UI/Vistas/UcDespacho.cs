using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Módulo "Almacén y despacho". Se trabaja SIEMPRE con un solo almacén de salida a la vez (Centro Norte o Centro Sur):
    /// su buffer FIFO, su cola de prioridad, sus vehículos disponibles y solo los paquetes que salen de ese origen.
    /// Se puede filtrar por destino o por ruta A→B (paquetes cuyo destino está sobre el camino más corto) y el vehículo sale cargado.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcDespacho : UserControl, IVistaModulo
    {
        private readonly SistemaLogistico _sistema;
        private readonly Action _alCambiar;

        private readonly ComboBox _cmbAlmacen = Ui.Combo(240);
        private readonly ComboBox _cmbDestino = Ui.Combo(260);
        private readonly CheckBox _chkSoloRuta = new CheckBox { Text = "Solo paquetes sobre la ruta (origen → destino)", AutoSize = true, Margin = new Padding(8, 7, 3, 3) };
        private readonly ComboBox _cmbVehiculo = Ui.Combo(300);
        private readonly ComboBox _cmbReubicar = Ui.Combo(200);
        private readonly ComboBox _cmbFiltroEstado = Ui.Combo(150);

        private readonly ListBox _lstBuffer = new ListBox { Font = Ui.FuenteMono, IntegralHeight = false };
        private readonly Label _lblBuffer = Ui.Etiqueta("");
        private readonly Label _lblFlota = Ui.Etiqueta("");
        private readonly Label _lblFiltro = Ui.Etiqueta("");
        private readonly DataGridView _tablaCola = Ui.Tabla("#", "Guía", "Servicio", "Destino", "Peso kg", "Volumen cm³", "Especial");
        private readonly DataGridView _tablaFlota = Ui.Tabla("Placa", "Vehículo", "Estado", "Ubicación", "Carga kg", "Capacidad kg", "Ocupación", "Pedidos");
        private readonly ListBox _lstPedidosVehiculo = new ListBox { Font = Ui.FuenteMono, IntegralHeight = false };
        private readonly TextBox _txtHoja = Ui.Texto(300, multilinea: true);
        private readonly NumericUpDown _numMaximo = Ui.Numero(1, 100_000, 20);

        private bool _actualizando;

        public UcDespacho(SistemaLogistico sistema, Action alCambiar)
        {
            _sistema = sistema;
            _alCambiar = alCambiar;
            Dock = DockStyle.Fill;

            foreach (var a in _sistema.Almacenes()) { _cmbAlmacen.Items.Add(a); _cmbReubicar.Items.Add(a); }
            _cmbAlmacen.SelectedIndex = 0;
            _cmbReubicar.SelectedIndex = _cmbReubicar.Items.Count > 1 ? 1 : 0;
            _cmbFiltroEstado.Items.AddRange(new object[] { "Todos los estados", EstadoVehiculo.Disponible, EstadoVehiculo.EnRuta, EstadoVehiculo.EnReparacion });
            _cmbFiltroEstado.SelectedIndex = 0;
            _cmbDestino.Items.Add("(cualquier destino)");
            foreach (var n in _sistema.Ruteo.Nodos()) if (n.Tipo == TipoNodo.Domicilio) _cmbDestino.Items.Add(n);
            _cmbDestino.SelectedIndex = 0;

            _cmbAlmacen.SelectedIndexChanged += (_, __) => { if (!_actualizando) Refrescar(); };
            _cmbDestino.SelectedIndexChanged += (_, __) => { if (!_actualizando) ActualizarFiltroEtiqueta(); };
            _chkSoloRuta.CheckedChanged += (_, __) => { if (!_actualizando) ActualizarFiltroEtiqueta(); };
            _cmbFiltroEstado.SelectedIndexChanged += (_, __) => { if (!_actualizando) LlenarFlota(); };
            _tablaFlota.SelectionChanged += (_, __) => MostrarPedidosDelVehiculo();

            // Paso 0: elegir el almacén de trabajo (selector segmentado; el combo oculto conserva la lógica original)
            var selector = new Segmentado { Margin = new Padding(3, 2, 12, 2) };
            var nombres = new System.Collections.Generic.List<string>();
            foreach (var a in _sistema.Almacenes()) nombres.Add(a.Nombre);
            selector.PonerOpciones(nombres);
            selector.Indice = 0;
            selector.SeleccionCambiada += (_, __) => { if (selector.Indice >= 0) _cmbAlmacen.SelectedIndex = selector.Indice; };
            var barraAlmacen = Ui.Barra(Ui.Fila(Ui.Etiqueta("Almacén de salida"), selector,
                Ui.Nota("Toda la operación (buffer, cola, vehículos y pedidos) corresponde a este origen.")));

            // 1 y 2: buffer y cola
            var panelBuffer = new Panel { Dock = DockStyle.Fill };
            _lstBuffer.Dock = DockStyle.Fill;
            panelBuffer.Controls.Add(_lstBuffer);
            panelBuffer.Controls.Add(Ui.Fila(Ui.Boton("Procesar buffer → cola", (_, __) => Ui.Ejecutar(this, Procesar), principal: true), _lblBuffer));

            var panelCola = new Panel { Dock = DockStyle.Fill };
            panelCola.Controls.Add(_tablaCola);
            panelCola.Controls.Add(Ui.Fila(_chkSoloRuta, Ui.Etiqueta("Destino:"), _cmbDestino, _lblFiltro));
            panelCola.Controls.Add(Ui.Fila(Ui.Etiqueta("Vehículo (solo disponibles aquí):"), _cmbVehiculo,
                Ui.Etiqueta("Máx.:"), _numMaximo,
                Ui.Boton("Cargar paquetes", (_, __) => Ui.Ejecutar(this, Asignar), principal: true)));

            // 3 y 4: flota y hoja de ruta
            var panelFlota = new Panel { Dock = DockStyle.Fill };
            panelFlota.Controls.Add(_tablaFlota);
            panelFlota.Controls.Add(Ui.Fila(
                Ui.Boton("Despachar vehículo", (_, __) => Ui.Ejecutar(this, Despachar), principal: true),
                Ui.Boton("Enviar a reparación", (_, __) => Ui.Ejecutar(this, Reparar)),
                Ui.Boton("Habilitar", (_, __) => Ui.Ejecutar(this, Habilitar)),
                Ui.Etiqueta("Reubicar en:"), _cmbReubicar,
                Ui.Boton("Reubicar", (_, __) => Ui.Ejecutar(this, Reubicar))));
            panelFlota.Controls.Add(Ui.Fila(_lblFlota));

            var panelRuta = new Panel { Dock = DockStyle.Fill };
            _txtHoja.Dock = DockStyle.Fill;
            _lstPedidosVehiculo.Dock = DockStyle.Top;
            _lstPedidosVehiculo.Height = 120;
            panelRuta.Controls.Add(_txtHoja);
            panelRuta.Controls.Add(Ui.Fila(Ui.Boton("Confirmar entrega del pedido seleccionado", (_, __) => Ui.Ejecutar(this, ConfirmarEntrega))));
            panelRuta.Controls.Add(_lstPedidosVehiculo);

            var arriba = Ui.Dividir(Ui.Grupo("1. Buffer de recepción (cola FIFO)", panelBuffer),
                                    Ui.Grupo("2. Cola de prioridad (montículo): filtrar y cargar", panelCola),
                                    Orientation.Vertical, 400);
            var tarjetaFlota = Ui.Grupo("3. Flota: estado y ubicación de cada vehículo", panelFlota);
            var filtroFlota = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.White };
            filtroFlota.Controls.Add(Ui.Etiqueta("Ver:"));
            filtroFlota.Controls.Add(_cmbFiltroEstado);
            tarjetaFlota.PonerAcciones(filtroFlota);
            var abajo = Ui.Dividir(tarjetaFlota,
                                   Ui.Grupo("4. Carga del vehículo y hoja de ruta", panelRuta),
                                   Orientation.Vertical, 700);
            var cuerpo = Ui.Dividir(arriba, abajo, Orientation.Horizontal, 310);
            _lstBuffer.BorderStyle = BorderStyle.None;
            _lstPedidosVehiculo.BorderStyle = BorderStyle.None;
            _tablaCola.ConMensajeVacio("La cola de prioridad está vacía. Procesa el buffer para llenarla.");
            Controls.Add(cuerpo);
            Controls.Add(barraAlmacen);
        }

        private NodoDistribucion Almacen => (NodoDistribucion)_cmbAlmacen.SelectedItem!;

        /// <summary>Filtro vigente: destino exacto, ruta origen→destino, o ninguno.</summary>
        private Predicate<Pedido>? FiltroActual()
        {
            if (_cmbDestino.SelectedItem is not NodoDistribucion destino) return null;
            return _chkSoloRuta.Checked
                ? ServicioFiltros.PorRuta(_sistema.Ruteo, Almacen.Id, destino.Id)
                : ServicioFiltros.PorDestino(destino.Id);
        }

        private void ActualizarFiltroEtiqueta()
        {
            if (_cmbDestino.SelectedItem is not NodoDistribucion destino) { _lblFiltro.Text = "   Sin filtro: se carga por prioridad."; LlenarCola(); return; }
            if (_chkSoloRuta.Checked)
            {
                var ruta = _sistema.Ruteo.NodosDeRuta(Almacen.Id, destino.Id);
                _lblFiltro.Text = ruta.Cantidad == 0
                    ? "   No hay camino hacia ese destino."
                    : "   Ruta: " + string.Join(" → ", ruta);
            }
            else _lblFiltro.Text = "   Solo paquetes con destino " + destino.Id;
            LlenarCola();
        }

        private void Procesar()
        {
            int movidos = _sistema.ProcesarRecepcion(Almacen.Id);
            _txtHoja.Text = $"{movidos} pedidos de {Almacen.Nombre} pasaron del buffer a la cola de prioridad.";
            _alCambiar();
        }

        private void Asignar()
        {
            string? placa = (_cmbVehiculo.SelectedItem as Vehiculo)?.Placa;
            if (placa == null) throw new InvalidOperationException("No hay vehículos disponibles en este almacén. Habilita o reubica uno.");
            var asignaciones = _sistema.AsignarCarga((int)_numMaximo.Value, out int sinCapacidad, Almacen.Id, FiltroActual(), placa);
            var sb = new StringBuilder($"Cargados en {placa}: {asignaciones.Cantidad}");
            if (sinCapacidad > 0) sb.Append($" · No cupieron (regresan a la cola): {sinCapacidad}");
            sb.AppendLine();
            foreach (var a in asignaciones) sb.AppendLine($"  {a.Pedido.Id} [{a.Pedido.Servicio}] → destino {a.Pedido.Paquete.NodoDestinoId}");
            if (asignaciones.Cantidad == 0) sb.AppendLine("Ningún paquete cumple el filtro o cabe en el vehículo (peso y volumen).");
            _txtHoja.Text = sb.ToString();
            _alCambiar();
        }

        private void Despachar()
        {
            var vehiculo = VehiculoSeleccionado() ?? throw new InvalidOperationException("Selecciona un vehículo de la tabla de flota.");
            double minimo = ConfiguracionSistema.Actual.OcupacionRecomendadaSalidaPct;
            if (vehiculo.CantidadPedidos > 0 && vehiculo.PorcentajeOcupacion < minimo)
            {
                var r = MessageBox.Show(this, $"El vehículo {vehiculo.Placa} saldría con {vehiculo.PorcentajeOcupacion:0}% de ocupación " +
                                              $"(se recomienda al menos {minimo:0}%). ¿Despachar de todos modos?",
                                        "Ocupación baja", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
            }
            var hoja = _sistema.DespacharVehiculo(vehiculo.Placa);
            _txtHoja.Text = FormatearHoja(vehiculo.Placa, hoja);
            _alCambiar();
        }

        private void Reparar()
        {
            var v = VehiculoSeleccionado() ?? throw new InvalidOperationException("Selecciona un vehículo.");
            _sistema.EnviarAReparacion(v.Placa);
            _alCambiar();
        }

        private void Habilitar()
        {
            var v = VehiculoSeleccionado() ?? throw new InvalidOperationException("Selecciona un vehículo.");
            _sistema.HabilitarVehiculo(v.Placa);
            _alCambiar();
        }

        private void Reubicar()
        {
            var v = VehiculoSeleccionado() ?? throw new InvalidOperationException("Selecciona un vehículo.");
            var destino = (NodoDistribucion)_cmbReubicar.SelectedItem!;
            _sistema.ReubicarVehiculo(v.Placa, destino.Id);
            _alCambiar();
        }

        private void ConfirmarEntrega()
        {
            if (_lstPedidosVehiculo.SelectedItem is not Pedido pedido)
                throw new InvalidOperationException("Selecciona un pedido de la lista de carga del vehículo.");
            _sistema.ConfirmarEntrega(pedido.Id);
            _alCambiar();
        }

        public static string FormatearHoja(string placa, HojaDeRuta hoja)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"HOJA DE RUTA · {placa}");
            sb.AppendLine($"Salida: {hoja.Origen.Nombre}");
            sb.AppendLine($"Distancia total: {hoja.DistanciaTotalKm:0.0} km · Tiempo estimado: {hoja.TiempoEstimadoMin:0} min ({ConfiguracionSistema.Actual.VelocidadPromedioKmH:0} km/h)");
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
            if (_sistema.ObtenerRutaActiva(v.Placa, out var hoja)) _txtHoja.Text = FormatearHoja(v.Placa, hoja);
        }

        private void LlenarCola()
        {
            const int maximoFilas = 1_000;
            var cola = _sistema.DespachoDe(Almacen.Id).ColaEnOrdenDeSalida();
            var filtro = FiltroActual();
            _tablaCola.SuspendLayout();
            _tablaCola.Rows.Clear();
            int mostrados = 0;
            for (int i = 0; i < cola.Length && mostrados < maximoFilas; i++)
            {
                var p = cola[i];
                if (filtro != null && !filtro(p)) continue;
                int fila = _tablaCola.Rows.Add(i + 1, p.Id, p.Servicio, p.Paquete.NodoDestinoId, p.Paquete.PesoKg.ToString("N2"),
                                               p.Paquete.VolumenCm3.ToString("N0"), p.Paquete.EsCargaEspecial ? "sí" : "");
                if (p.EsExpress) _tablaCola.Rows[fila].Cells[2].Style.ForeColor = Ui.Acento;
                mostrados++;
            }
            _tablaCola.ResumeLayout();
        }

        private void LlenarFlota()
        {
            string? seleccion = _tablaFlota.CurrentRow?.Cells[0].Value?.ToString();
            EstadoVehiculo? estado = _cmbFiltroEstado.SelectedItem is EstadoVehiculo e ? e : (EstadoVehiculo?)null;
            _tablaFlota.Rows.Clear();
            foreach (var v in _sistema.Flota.Filtrar(estado))
            {
                int fila = _tablaFlota.Rows.Add(v.Placa, v.Descripcion, v.Estado, v.UbicacionDescripcion, v.CargaKg.ToString("N1"),
                                                v.CapacidadKg.ToString("N0"), $"{v.PorcentajeOcupacion:0}%", v.CantidadPedidos);
                _tablaFlota.Rows[fila].Cells[2].Style.ForeColor = Ui.ColorDeEstado(v.Estado.ToString());
                if (v.Placa == seleccion) _tablaFlota.CurrentCell = _tablaFlota.Rows[fila].Cells[0];
            }

            var sb = new StringBuilder($"{_sistema.Flota.Cantidad} vehículos  ·  ");
            foreach (var r in _sistema.ResumenFlota())
                sb.Append($"{r.UbicacionId}: {r.Disponibles} disp., {r.EnRuta} ruta, {r.EnReparacion} rep.   ");
            _lblFlota.Text = sb.ToString();
            MostrarPedidosDelVehiculo();
        }

        public void Refrescar()
        {
            _actualizando = true;
            try
            {
                var despacho = _sistema.DespachoDe(Almacen.Id);
                var buffer = despacho.ContenidoBuffer();
                _lstBuffer.BeginUpdate();
                _lstBuffer.Items.Clear();
                foreach (var p in buffer) _lstBuffer.Items.Add(p);
                _lstBuffer.EndUpdate();
                string tipo = despacho.Buffer is ColaCircular<Pedido> cc
                    ? $"Estático (cola circular, capacidad {cc.Capacidad})"
                    : "Dinámico (cola enlazada)";
                _lblBuffer.Text = $"  {buffer.Length} en espera · {tipo}";

                // Solo los vehículos DISPONIBLES en este almacén pueden elegirse para cargar
                object? previo = _cmbVehiculo.SelectedItem;
                _cmbVehiculo.Items.Clear();
                foreach (var v in _sistema.Flota.DisponiblesEn(Almacen.Id)) _cmbVehiculo.Items.Add(v);
                if (_cmbVehiculo.Items.Count > 0)
                {
                    int indice = previo != null ? _cmbVehiculo.Items.IndexOf(previo) : -1;
                    _cmbVehiculo.SelectedIndex = indice >= 0 ? indice : 0;
                }

                LlenarCola();
                LlenarFlota();
                if (_cmbDestino.SelectedItem is NodoDistribucion) ActualizarFiltroEtiqueta();
                else _lblFiltro.Text = "   Sin filtro: se carga por prioridad.";
            }
            finally
            {
                _actualizando = false;
            }
        }
    }
}
