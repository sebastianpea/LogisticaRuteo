using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Ventana principal: barra de navegación a la IZQUIERDA (azul marino) y un área de contenido que muestra un módulo a la vez.
    /// Cuando un módulo cambia datos, se refrescan todos (las vistas no se conocen entre sí).
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class FrmPrincipal : Form
    {
        private sealed class Modulo
        {
            public string Titulo = "";
            public string Descripcion = "";
            public Control Vista = null!;
            public Button Boton = null!;
        }

        private readonly Panel _barraLateral = new Panel { Dock = DockStyle.Left, Width = 236, BackColor = Ui.AzulMarino };
        private readonly Panel _navegacion = new Panel { Dock = DockStyle.Fill, BackColor = Ui.AzulMarino };
        private readonly Panel _contenido = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Fondo, Padding = new Padding(14) };
        private readonly Label _lblTitulo = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 15f), ForeColor = Ui.AzulMarino };
        private readonly Label _lblDescripcion = new Label { AutoSize = true, ForeColor = Ui.TextoSuave };
        private readonly ToolStripStatusLabel _lblEstado = new ToolStripStatusLabel();
        private readonly ComboBox _cmbBuffer = Ui.Combo(200);
        private readonly List<Modulo> _modulos = new List<Modulo>();
        private readonly string? _rutaConfig;
        private SistemaLogistico _sistema = null!;
        private Modulo? _actual;

        public FrmPrincipal(string? rutaConfig = null)
        {
            _rutaConfig = rutaConfig;
            Text = ConfiguracionSistema.Actual.NombreEmpresa + " · Gestión logística y ruteo dinámico";
            Width = 1500;
            Height = 900;
            MinimumSize = new Size(1200, 720);
            StartPosition = FormStartPosition.CenterScreen;
            Font = Ui.Fuente;
            BackColor = Ui.Fondo;

            _cmbBuffer.Items.AddRange(new object[] { "Buffer estático (circular)", "Buffer dinámico (enlazado)" });
            _cmbBuffer.SelectedIndex = 0;

            var encabezado = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.White, Padding = new Padding(18, 8, 18, 8) };
            _lblTitulo.Location = new Point(18, 6);
            _lblDescripcion.Location = new Point(20, 38);
            encabezado.Controls.Add(_lblTitulo);
            encabezado.Controls.Add(_lblDescripcion);

            var barraEstado = new StatusStrip { BackColor = Color.White };
            barraEstado.Items.Add(_lblEstado);

            ArmarBarraLateral();

            // Orden de inserción: lo que se agrega al final se acomoda primero en el borde correspondiente
            Controls.Add(_contenido);
            Controls.Add(encabezado);
            Controls.Add(_barraLateral);
            Controls.Add(barraEstado);

            Reiniciar();
        }

        private void ArmarBarraLateral()
        {
            var marca = new Label
            {
                Text = "Cenzontle\nLogística",
                Dock = DockStyle.Top,
                Height = 78,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 15f),
                Padding = new Padding(18, 14, 0, 0)
            };
            var pie = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 216,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(14, 8, 10, 8),
                BackColor = Ui.AzulMarinoClaro
            };
            pie.Controls.Add(new Label { Text = "ESCENARIO", ForeColor = Color.FromArgb(148, 163, 184), AutoSize = true, Font = new Font("Segoe UI Semibold", 8f) });
            pie.Controls.Add(_cmbBuffer);
            pie.Controls.Add(BotonLateral("Reiniciar demo", (_, __) => Reiniciar()));
            pie.Controls.Add(BotonLateral("Abrir escenario JSON…", (_, __) => Ui.Ejecutar(this, AbrirEscenario)));
            pie.Controls.Add(BotonLateral("Guardar escenario JSON…", (_, __) => Ui.Ejecutar(this, GuardarEscenario)));

            // El último control agregado se acomoda primero en su borde: navegación (fill) → pie (abajo) → marca (arriba)
            _barraLateral.Controls.Add(_navegacion);
            _barraLateral.Controls.Add(pie);
            _barraLateral.Controls.Add(marca);
        }

        private static Button BotonLateral(string texto, EventHandler alPulsar)
        {
            var b = new Button
            {
                Text = texto,
                Width = 204,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                BackColor = Ui.AzulMarinoClaro,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 3, 0, 3)
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
            b.Click += alPulsar;
            return b;
        }

        private Button BotonNavegacion(Modulo m)
        {
            var b = new Button
            {
                Text = "   " + m.Titulo,
                Dock = DockStyle.Top,
                Height = 46,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Ui.AzulMarino,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 10.5f),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Ui.AzulMarinoClaro;
            b.Click += (_, __) => Mostrar(m);
            return b;
        }

        /// <summary>Crea un sistema nuevo con datos de demostración (dos almacenes, flota repartida, pedidos de ambos orígenes).</summary>
        private void Reiniciar()
        {
            var cfg = ConfiguracionSistema.Actual;
            _sistema = SistemaLogistico.CrearDemo(bufferEstatico: _cmbBuffer.SelectedIndex == 0, capacidadBuffer: cfg.CapacidadBufferEstatico);
            _sistema.GenerarPedidosAleatorios(cfg.PedidosDemoIniciales, cfg.SemillaDatos, repartirAlmacenes: true);
            ConstruirModulos();
        }

        private void AbrirEscenario()
        {
            using var dialogo = new OpenFileDialog { Filter = "Escenario JSON (*.json)|*.json", Title = "Abrir escenario" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            var (sistema, importacion) = ServicioPersistencia.CargarEscenario(dialogo.FileName, _cmbBuffer.SelectedIndex == 0,
                                                                              ConfiguracionSistema.Actual.CapacidadBufferEstatico);
            _sistema = sistema;
            ConstruirModulos();
            MessageBox.Show(this, "Escenario cargado: " + importacion, "Escenario", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void GuardarEscenario()
        {
            using var dialogo = new SaveFileDialog { Filter = "Escenario JSON (*.json)|*.json", FileName = "escenario.json", Title = "Guardar escenario" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            ServicioPersistencia.GuardarEscenario(_sistema, dialogo.FileName, "Escenario guardado desde la aplicación");
            MessageBox.Show(this, "Se guardó la red, la flota y " + _sistema.Catalogo.Cantidad.ToString("N0") + " pedidos.", "Escenario");
        }

        private void ConstruirModulos()
        {
            string? seleccionado = _actual?.Titulo;
            foreach (var m in _modulos) m.Vista.Dispose();
            _contenido.Controls.Clear();
            _navegacion.Controls.Clear();
            _modulos.Clear();
            _actual = null;

            Agregar("Pedidos y catálogo", "Alta, búsqueda por guía (Hash, ABB, secuencial), duplicados e importación JSON.", new UcPedidos(_sistema, AlCambiar));
            Agregar("Almacén y despacho", "Dos almacenes, vehículos disponibles, filtros por ruta y salida con carga.", new UcDespacho(_sistema, AlCambiar));
            Agregar("Red y rutas", "Grafo editable: vértices, tramos con peso, islas y Dijkstra paso a paso.", new UcRutas(_sistema, AlCambiar));
            Agregar("Ordenar lotes", "Orden por peso, código postal, urgencia y orden de ruta.", new UcOrdenamiento(_sistema));
            Agregar("Auditoría", "Pila de operaciones con selección múltiple, deshacer y exportación.", new UcAuditoria(_sistema, AlCambiar));
            Agregar("Banco de pruebas", "Benchmark por partes con barra de progreso y tablas comparativas en vivo.", new UcBenchmark());

            // los botones se agregan en orden inverso porque Dock=Top apila el último agregado arriba
            for (int i = _modulos.Count - 1; i >= 0; i--) _navegacion.Controls.Add(_modulos[i].Boton);

            Modulo inicial = _modulos[0];
            foreach (var m in _modulos) if (m.Titulo == seleccionado) inicial = m;
            Mostrar(inicial);
            AlCambiar();
        }

        private void Agregar(string titulo, string descripcion, Control vista)
        {
            var m = new Modulo { Titulo = titulo, Descripcion = descripcion, Vista = vista };
            vista.Dock = DockStyle.Fill;
            vista.Visible = false;
            m.Boton = BotonNavegacion(m);
            _contenido.Controls.Add(vista);
            _modulos.Add(m);
        }

        private void Mostrar(Modulo m)
        {
            foreach (var otro in _modulos)
            {
                bool activo = otro == m;
                otro.Vista.Visible = activo;
                otro.Boton.BackColor = activo ? Ui.Primario : Ui.AzulMarino;
                otro.Boton.ForeColor = activo ? Color.White : Color.FromArgb(203, 213, 225);
            }
            _actual = m;
            _lblTitulo.Text = m.Titulo;
            _lblDescripcion.Text = m.Descripcion;
            if (m.Vista is IVistaModulo vista) vista.Refrescar();
            ActualizarBarra();
        }

        /// <summary>Se llama después de cualquier operación que modifica el sistema.</summary>
        private void AlCambiar()
        {
            foreach (var m in _modulos)
                if (m.Vista is IVistaModulo vista && (m == _actual || m.Vista.Visible)) vista.Refrescar();
            ActualizarBarra();
        }

        private void ActualizarBarra()
        {
            var g = _sistema.Ruteo.Grafo;
            _lblEstado.Text = $"Pedidos: {_sistema.Catalogo.Cantidad:N0}   ·   En buffer: {_sistema.TotalEnBuffer:N0}   ·   En almacén: {_sistema.TotalEnAlmacen:N0}   ·   " +
                              $"Auditoría: {_sistema.Auditoria.Cantidad:N0} operaciones   ·   Red: {g.CantidadVertices} nodos, {g.CantidadAristas} tramos   ·   " +
                              $"Config: {(_rutaConfig == null ? "valores por omisión" : System.IO.Path.GetFileName(_rutaConfig))}";
        }
    }
}
