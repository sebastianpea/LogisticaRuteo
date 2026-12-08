using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>Tablero de inicio: indicadores de la operación, pedidos por estado, flota por almacén y actividad reciente.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class UcResumen : UserControl, IVistaModulo
    {
        private readonly SistemaLogistico _sistema;
        private readonly Action<int> _irAModulo;
        private readonly IndicadorTile _kPedidos = new IndicadorTile { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0) };
        private readonly IndicadorTile _kAlmacen = new IndicadorTile { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0) };
        private readonly IndicadorTile _kFlota = new IndicadorTile { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0) };
        private readonly IndicadorTile _kRed = new IndicadorTile { Dock = DockStyle.Fill, Margin = new Padding(0) };
        private readonly Dona _dona = new Dona { Dock = DockStyle.Fill };
        private readonly BarrasHorizontales _flota = new BarrasHorizontales { Dock = DockStyle.Fill };
        private readonly DataGridView _actividad = Ui.Tabla("Hora", "Operación", "Guía", "Detalle");

        public UcResumen(SistemaLogistico sistema, Action<int> irAModulo)
        {
            _sistema = sistema;
            _irAModulo = irAModulo;
            BackColor = Ui.Fondo;
            _actividad.ConMensajeVacio("Aún no hay operaciones registradas.");
            _actividad.Columns[0].FillWeight = 55; _actividad.Columns[1].FillWeight = 90; _actividad.Columns[2].FillWeight = 90; _actividad.Columns[3].FillWeight = 280;

            var kpis = new TableLayoutPanel { Dock = DockStyle.Top, Height = 108, ColumnCount = 4, RowCount = 1, BackColor = Ui.Fondo };
            for (int i = 0; i < 4; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            kpis.Controls.Add(_kPedidos, 0, 0);
            kpis.Controls.Add(_kAlmacen, 1, 0);
            kpis.Controls.Add(_kFlota, 2, 0);
            kpis.Controls.Add(_kRed, 3, 0);

            var tarjetaDona = Ui.Grupo("Pedidos por estado", _dona, "Situación actual del catálogo");
            var tarjetaFlota = Ui.Grupo("Flota por almacén", _flota, "Vehículos disponibles en cada base");
            var fila = new TableLayoutPanel { Dock = DockStyle.Top, Height = 270, ColumnCount = 2, RowCount = 1, BackColor = Ui.Fondo, Margin = new Padding(0) };
            fila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            fila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tarjetaDona.Margin = new Padding(0, 0, 6, 0);
            tarjetaFlota.Margin = new Padding(6, 0, 0, 0);
            fila.Controls.Add(tarjetaDona, 0, 0);
            fila.Controls.Add(tarjetaFlota, 1, 0);

            var tarjetaActividad = Ui.Grupo("Actividad reciente", _actividad, "Últimas operaciones del registro de auditoría");
            var ver = Ui.Boton("Ver auditoría", (_, __) => _irAModulo(5));
            ((BotonUi)ver).Estilo = EstiloBoton.Texto;
            tarjetaActividad.PonerAcciones(ver);

            Controls.Add(tarjetaActividad);
            Controls.Add(Separador());
            Controls.Add(fila);
            Controls.Add(Separador());
            Controls.Add(kpis);
        }

        private static Panel Separador() => new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Ui.Fondo };

        public void Refrescar()
        {
            var cat = _sistema.Catalogo;
            int[] porEstado = new int[Enum.GetValues(typeof(EstadoPedido)).Length];
            foreach (var p in cat.ListarOrdenados()) porEstado[(int)p.Estado]++;
            int activos = porEstado[(int)EstadoPedido.Recibido] + porEstado[(int)EstadoPedido.EnAlmacen] + porEstado[(int)EstadoPedido.Asignado] + porEstado[(int)EstadoPedido.EnRuta];

            int disp = 0, ruta = 0, rep = 0, total = _sistema.Flota.Cantidad;
            foreach (var v in _sistema.Flota.Vehiculos)
            {
                if (v.Estado == EstadoVehiculo.Disponible) disp++;
                else if (v.Estado == EstadoVehiculo.EnRuta) ruta++;
                else rep++;
            }
            var g = _sistema.Ruteo.Grafo;

            _kPedidos.Poner("Pedidos registrados", cat.Cantidad.ToString("N0"), activos.ToString("N0") + " en proceso", Icono.Pedidos, Ui.Primario, Ui.PrimarioSuave);
            _kAlmacen.Poner("En almacenes", _sistema.TotalEnAlmacen.ToString("N0"), _sistema.TotalEnBuffer.ToString("N0") + " esperando en buffer", Icono.Almacen, Ui.Acento, Ui.AcentoSuave);
            _kFlota.Poner("Flota disponible", disp + " / " + total, ruta + " en ruta · " + rep + " en reparación", Icono.Camion, Ui.Exito, Ui.ExitoSuave);
            _kRed.Poner("Red de distribución", g.CantidadVertices + " nodos", g.CantidadAristas + " tramos conectados", Icono.Red, Color.FromArgb(124, 58, 237), Color.FromArgb(237, 233, 254));

            _dona.TextoCentro = cat.Cantidad.ToString("N0");
            _dona.SubtextoCentro = "pedidos";
            var datos = new List<DatoGrafica>();
            void Agregar(EstadoPedido e) { if (Ui.Insignia(e.ToString(), out var f, out var t, out var et)) datos.Add(new DatoGrafica(et, porEstado[(int)e], t)); }
            Agregar(EstadoPedido.Recibido); Agregar(EstadoPedido.EnAlmacen); Agregar(EstadoPedido.Asignado);
            Agregar(EstadoPedido.EnRuta); Agregar(EstadoPedido.Entregado); Agregar(EstadoPedido.Cancelado);
            _dona.Poner(datos);

            var barras = new List<DatoGrafica>();
            foreach (var a in _sistema.Almacenes())
            {
                int n = 0;
                foreach (var v in _sistema.Flota.Vehiculos) if (v.UbicacionId == a.Id && v.EstaDisponible) n++;
                barras.Add(new DatoGrafica(a.Nombre, n, Ui.Primario));
            }
            _flota.Maximo = Math.Max(3, total);
            _flota.Poner(barras);

            _actividad.Rows.Clear();
            int mostradas = 0;
            foreach (var r in _sistema.Auditoria.Historial())
            {
                if (mostradas++ >= 8) break;
                _actividad.Rows.Add(r.Fecha.ToString("HH:mm:ss"), r.Operacion.ToString(), r.GuiaPedido, r.Descripcion);
            }
            _actividad.ClearSelection();
        }
    }
}
