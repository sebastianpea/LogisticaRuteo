using System;
using System.Drawing;
using System.Windows.Forms;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Ventana principal. Crea el sistema de la empresa ficticia y arma una pestaña por módulo.
    /// Cuando una pestaña cambia datos, se refrescan todas (las vistas no se conocen entre sí).
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class FrmPrincipal : Form
    {
        private readonly TabControl _pestanas = new TabControl { Dock = DockStyle.Fill, Font = Ui.Fuente, Padding = new Point(14, 6) };
        private readonly ToolStripStatusLabel _lblEstado = new ToolStripStatusLabel();
        private readonly ComboBox _cmbBuffer = Ui.Combo(230);
        private SistemaLogistico _sistema = null!;

        public FrmPrincipal()
        {
            Text = "Paquetería Cenzontle Logística · Sistema de Gestión Logística y Ruteo Dinámico";
            Width = 1400;
            Height = 860;
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen;
            Font = Ui.Fuente;
            BackColor = Ui.Fondo;

            _cmbBuffer.Items.AddRange(new object[] { "Buffer estático (cola circular, 50)", "Buffer dinámico (cola enlazada)" });
            _cmbBuffer.SelectedIndex = 0;

            var encabezado = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Ui.Primario, Padding = new Padding(14, 8, 14, 8) };
            var titulo = new Label
            {
                Text = "Paquetería Cenzontle Logística",
                Font = new Font("Segoe UI Semibold", 15f),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(14, 6)
            };
            var subtitulo = new Label
            {
                Text = "Proyecto Integrador III · Estructura de Datos + Fundamentos de Sistemas de Información (empresa ficticia)",
                ForeColor = Color.FromArgb(204, 251, 241),
                AutoSize = true,
                Location = new Point(16, 34)
            };
            var opciones = Ui.Fila(_cmbBuffer, Ui.Boton("Reiniciar sistema", (_, __) => Reiniciar()));
            opciones.Dock = DockStyle.Right;
            opciones.BackColor = Ui.Primario;
            encabezado.Controls.Add(titulo);
            encabezado.Controls.Add(subtitulo);
            encabezado.Controls.Add(opciones);

            var barra = new StatusStrip();
            barra.Items.Add(_lblEstado);

            Controls.Add(_pestanas);
            Controls.Add(encabezado);
            Controls.Add(barra);

            _pestanas.SelectedIndexChanged += (_, __) => RefrescarPestanaActual();
            Reiniciar();
        }

        /// <summary>Crea un sistema nuevo con datos de ejemplo (útil para la demostración del video).</summary>
        private void Reiniciar()
        {
            bool estatico = _cmbBuffer.SelectedIndex == 0;
            _sistema = SistemaLogistico.CrearDemo(bufferEstatico: estatico, capacidadBuffer: 50);
            _sistema.GenerarPedidosAleatorios(30, semilla: 2026);

            _pestanas.TabPages.Clear();
            Agregar("Pedidos y catálogo", new UcPedidos(_sistema, AlCambiar));
            Agregar("Almacén y despacho", new UcDespacho(_sistema, AlCambiar));
            Agregar("Auditoría (pila)", new UcAuditoria(_sistema, AlCambiar));
            Agregar("Red y rutas (Dijkstra)", new UcRutas(_sistema));
            Agregar("Ordenar lotes", new UcOrdenamiento());
            Agregar("Banco de pruebas", new UcBenchmark());
            AlCambiar();
        }

        private void Agregar(string titulo, Control vista)
        {
            var pagina = new TabPage(titulo) { BackColor = Ui.Fondo };
            pagina.Controls.Add(vista);
            _pestanas.TabPages.Add(pagina);
        }

        /// <summary>Se llama después de cualquier operación que modifica el sistema.</summary>
        private void AlCambiar()
        {
            foreach (TabPage pagina in _pestanas.TabPages)
                if (pagina.Controls.Count > 0 && pagina.Controls[0] is IVistaModulo vista) vista.Refrescar();
            ActualizarBarra();
        }

        private void RefrescarPestanaActual()
        {
            if (_pestanas.SelectedTab?.Controls.Count > 0 && _pestanas.SelectedTab.Controls[0] is IVistaModulo vista) vista.Refrescar();
            ActualizarBarra();
        }

        private void ActualizarBarra()
        {
            var d = _sistema.Despacho;
            _lblEstado.Text = $"Pedidos: {_sistema.Catalogo.Cantidad:N0}   ·   En buffer: {d.EnBuffer:N0}   ·   En almacén: {d.EnAlmacen:N0}   ·   " +
                              $"Operaciones en auditoría: {_sistema.Auditoria.Cantidad:N0}   ·   Red: {_sistema.Ruteo.Grafo.CantidadVertices} nodos, " +
                              $"{_sistema.Ruteo.Grafo.CantidadAristas} tramos";
        }
    }
}
