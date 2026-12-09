using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Ventana principal: menú lateral azul marino con iconos y contadores, encabezado con búsqueda global,
    /// área de contenido que muestra un módulo a la vez y barra de estado. Cuando un módulo cambia datos,
    /// se refrescan todos (las vistas no se conocen entre sí).
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class FrmPrincipal : Form
    {
        private sealed class Modulo
        {
            public string Titulo = "";
            public string Descripcion = "";
            public Icono Icono;
            public Control Vista = null!;
            public ItemNavegacion Item = null!;
        }

        private readonly Panel _barraLateral = new Panel { Dock = DockStyle.Left, Width = 268, BackColor = Ui.AzulMarino };
        private readonly Panel _navegacion = new Panel { Dock = DockStyle.Fill, BackColor = Ui.AzulMarino, Padding = new Padding(12, 6, 12, 6), AutoScroll = true };
        private readonly Panel _contenido = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Fondo, Padding = new Padding(24, 20, 24, 16) };
        private readonly Label _lblTitulo = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 16f), ForeColor = Ui.Tinta, BackColor = Color.White };
        private readonly Label _lblDescripcion = new Label { AutoSize = true, Font = Ui.Fuente, ForeColor = Ui.TextoSuave, BackColor = Color.White };
        private readonly Panel _barraEstado = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.White };
        private readonly Label _lblEstado = new Label { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = Ui.FuentePequena, ForeColor = Ui.TextoSuave, Padding = new Padding(16, 0, 0, 0) };
        private readonly CampoBusqueda _busqueda = new CampoBusqueda("Buscar guía de pedido…") { Width = 340 };
        private readonly TarjetaEscenario _tarjetaEscenario = new TarjetaEscenario();
        private readonly List<Modulo> _modulos = new List<Modulo>();
        private readonly string? _rutaConfig;
        private bool _bufferEstatico = true;
        private SistemaLogistico _sistema = null!;
        private Modulo? _actual;
        private ToolStripMenuItem _mnuEstatico = null!, _mnuDinamico = null!;

        public FrmPrincipal(string? rutaConfig = null)
        {
            _rutaConfig = rutaConfig;
            Text = ConfiguracionSistema.Actual.NombreEmpresa + " · Gestión logística y ruteo dinámico";
            Width = 1560;
            Height = 920;
            MinimumSize = new Size(1240, 740);
            StartPosition = FormStartPosition.CenterScreen;
            Font = Ui.Fuente;
            BackColor = Ui.Fondo;
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Iconos.IconoAplicacion(); } catch (Exception) { /* el icono es opcional */ }

            var encabezado = ArmarEncabezado();
            _barraEstado.Controls.Add(_lblEstado);
            _barraEstado.Paint += (_, e) => { using var l = new Pen(Ui.Borde); e.Graphics.DrawLine(l, 0, 0, _barraEstado.Width, 0); };
            ArmarBarraLateral();

            // Orden de inserción: lo que se agrega al final se acomoda primero en el borde correspondiente
            Controls.Add(_contenido);
            Controls.Add(encabezado);
            Controls.Add(_barraLateral);
            Controls.Add(_barraEstado);

            _busqueda.Buscar += BuscarGuiaGlobal;
            Shown += (_, __) => ActiveControl = null; // el foco inicial no debe quedar en el buscador
            Reiniciar();
        }

        private Panel ArmarEncabezado()
        {
            var e = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Color.White };
            e.Paint += (_, p) => { using var l = new Pen(Ui.Borde); p.Graphics.DrawLine(l, 0, e.Height - 1, e.Width, e.Height - 1); };
            _lblTitulo.Location = new Point(24, 12);
            _lblDescripcion.Location = new Point(26, 46);
            _busqueda.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _busqueda.Location = new Point(1560 - 252 - 340 - 40, 19);
            e.Controls.Add(_lblTitulo);
            e.Controls.Add(_lblDescripcion);
            e.Controls.Add(_busqueda);
            e.Resize += (_, __) => _busqueda.Left = e.Width - _busqueda.Width - 24;
            return e;
        }

        private void ArmarBarraLateral()
        {
            var marca = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Ui.AzulMarino };
            marca.Paint += (_, p) =>
            {
                var g = p.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var ruta = Ui.RectanguloRedondeado(new RectangleF(20, 20, 40, 40), 10)) using (var b = new SolidBrush(Ui.Primario)) g.FillPath(b, ruta);
                Iconos.Dibujar(g, Icono.Camion, new RectangleF(26, 26, 28, 28), Color.White, 1.7f);
                TextRenderer.DrawText(g, "Cenzontle", new Font("Segoe UI Semibold", 13f), new Rectangle(70, 19, 170, 24), Color.White, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, "LOGÍSTICA Y RUTEO", new Font("Segoe UI", 7.5f), new Rectangle(71, 42, 170, 16), Ui.TextoTenue, TextFormatFlags.NoPadding);
            };

            var pie = new Panel { Dock = DockStyle.Bottom, Height = 84, BackColor = Ui.AzulMarino, Padding = new Padding(12, 10, 12, 14) };
            _tarjetaEscenario.Dock = DockStyle.Fill;
            _tarjetaEscenario.Click += (_, __) => MostrarMenuEscenario();
            pie.Controls.Add(_tarjetaEscenario);

            // El último control agregado se acomoda primero en su borde: navegación (fill) → pie (abajo) → marca (arriba)
            _barraLateral.Controls.Add(_navegacion);
            _barraLateral.Controls.Add(pie);
            _barraLateral.Controls.Add(marca);
        }

        private void MostrarMenuEscenario()
        {
            var menu = new ContextMenuStrip { Font = Ui.Fuente, ShowImageMargin = false };
            _mnuEstatico = new ToolStripMenuItem("Buffer estático (circular)") { Checked = _bufferEstatico };
            _mnuDinamico = new ToolStripMenuItem("Buffer dinámico (enlazado)") { Checked = !_bufferEstatico };
            _mnuEstatico.Click += (_, __) => { _bufferEstatico = true; Reiniciar(); };
            _mnuDinamico.Click += (_, __) => { _bufferEstatico = false; Reiniciar(); };
            menu.Items.Add(new ToolStripLabel("Tipo de buffer de recepción") { ForeColor = Ui.TextoSuave });
            menu.Items.Add(_mnuEstatico);
            menu.Items.Add(_mnuDinamico);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Reiniciar con datos de demostración", null, (_, __) => Reiniciar());
            menu.Items.Add("Abrir escenario JSON…", null, (_, __) => Ui.Ejecutar(this, AbrirEscenario));
            menu.Items.Add("Guardar escenario JSON…", null, (_, __) => Ui.Ejecutar(this, GuardarEscenario));
            menu.Show(_tarjetaEscenario, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }

        /// <summary>Atajos: Ctrl+K enfoca la búsqueda global; Ctrl+1…8 cambian de módulo.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K)) { _busqueda.Enfocar(); return true; }
            if (keyData >= (Keys.Control | Keys.D1) && keyData <= (Keys.Control | Keys.D9))
            {
                int i = (int)(keyData & Keys.KeyCode) - (int)Keys.D1;
                if (i < _modulos.Count) { Mostrar(_modulos[i]); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuscarGuiaGlobal(string guia)
        {
            foreach (var m in _modulos)
                if (m.Vista is UcPedidos pedidos) { Mostrar(m); pedidos.BuscarGlobal(guia.ToUpperInvariant()); return; }
        }

        /// <summary>Crea un sistema nuevo con datos de demostración (dos almacenes, flota repartida, pedidos de ambos orígenes).</summary>
        private void Reiniciar()
        {
            var cfg = ConfiguracionSistema.Actual;
            _sistema = SistemaLogistico.CrearDemo(bufferEstatico: _bufferEstatico, capacidadBuffer: cfg.CapacidadBufferEstatico);
            _sistema.GenerarPedidosAleatorios(cfg.PedidosDemoIniciales, cfg.SemillaDatos, repartirAlmacenes: true);
            ConstruirModulos();
            Ui.Informar(this, "Datos de demostración cargados (" + (_bufferEstatico ? "buffer estático" : "buffer dinámico") + ").", TipoToast.Info);
        }

        private void AbrirEscenario()
        {
            using var dialogo = new OpenFileDialog { Filter = "Escenario JSON (*.json)|*.json", Title = "Abrir escenario" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            var (sistema, importacion) = ServicioPersistencia.CargarEscenario(dialogo.FileName, _bufferEstatico,
                                                                              ConfiguracionSistema.Actual.CapacidadBufferEstatico);
            _sistema = sistema;
            ConstruirModulos();
            Ui.Informar(this, "Escenario cargado: " + importacion, TipoToast.Exito);
        }

        private void GuardarEscenario()
        {
            using var dialogo = new SaveFileDialog { Filter = "Escenario JSON (*.json)|*.json", FileName = "escenario.json", Title = "Guardar escenario" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            ServicioPersistencia.GuardarEscenario(_sistema, dialogo.FileName, "Escenario guardado desde la aplicación");
            Ui.Informar(this, "Escenario guardado: red, flota y " + _sistema.Catalogo.Cantidad.ToString("N0") + " pedidos.", TipoToast.Exito);
        }

        private void ConstruirModulos()
        {
            string? seleccionado = _actual?.Titulo;
            foreach (var m in _modulos) m.Vista.Dispose();
            _contenido.Controls.Clear();
            _navegacion.Controls.Clear();
            _modulos.Clear();
            _actual = null;

            Agregar("Resumen", "Panorama de la operación: pedidos, almacenes, flota y actividad reciente.", Icono.Resumen, new UcResumen(_sistema, IrAModulo));
            Agregar("Pedidos y catálogo", "Alta, búsqueda por guía (Hash, ABB, secuencial), duplicados e importación JSON.", Icono.Pedidos, new UcPedidos(_sistema, AlCambiar));
            Agregar("Almacén y despacho", "Dos almacenes, vehículos disponibles, filtros por ruta y salida con carga.", Icono.Almacen, new UcDespacho(_sistema, AlCambiar));
            Agregar("Seguimiento de flota", "Dónde está cada camión, en qué parte de la ruta va, si puede hacer envíos y recargas en almacén.", Icono.Camion, new UcSeguimiento(_sistema, AlCambiar));
            Agregar("Red y rutas", "Grafo editable: vértices, tramos con peso, islas y Dijkstra paso a paso.", Icono.Red, new UcRutas(_sistema, AlCambiar));
            Agregar("Ordenar lotes", "Orden por peso, código postal, urgencia y orden de ruta.", Icono.Ordenar, new UcOrdenamiento(_sistema));
            Agregar("Auditoría", "Pila de operaciones con selección múltiple, deshacer y exportación.", Icono.Auditoria, new UcAuditoria(_sistema, AlCambiar));
            Agregar("Banco de pruebas", "Benchmark por partes con barra de progreso y tablas comparativas en vivo.", Icono.Banco, new UcBenchmark());

            // Dock=Top apila el último agregado arriba, por eso se agregan en orden inverso, con un rótulo de sección
            for (int i = _modulos.Count - 1; i >= 0; i--)
            {
                _navegacion.Controls.Add(_modulos[i].Item);
                if (i == 0) _navegacion.Controls.Add(Rotulo("GENERAL"));
                else if (i == 1) _navegacion.Controls.Add(Rotulo("OPERACIÓN"));
                else if (i == 5) _navegacion.Controls.Add(Rotulo("ANÁLISIS"));
            }

            Modulo inicial = _modulos[0];
            foreach (var m in _modulos) if (m.Titulo == seleccionado) inicial = m;
            Mostrar(inicial);
            AlCambiar();
        }

        private static Label Rotulo(string texto) => new Label
        {
            Text = texto,
            Dock = DockStyle.Top,
            Height = 30,
            Font = new Font("Segoe UI Semibold", 7.5f),
            ForeColor = Ui.TextoTenue,
            TextAlign = ContentAlignment.BottomLeft,
            Padding = new Padding(8, 0, 0, 4)
        };

        private void Agregar(string titulo, string descripcion, Icono icono, Control vista)
        {
            var m = new Modulo { Titulo = titulo, Descripcion = descripcion, Icono = icono, Vista = vista };
            vista.Dock = DockStyle.Fill;
            vista.Visible = false;
            m.Item = new ItemNavegacion { Titulo = titulo, Icono = icono, Dock = DockStyle.Top };
            m.Item.Click += (_, __) => Mostrar(m);
            _contenido.Controls.Add(vista);
            _modulos.Add(m);
        }

        private void IrAModulo(int indice)
        {
            if (indice >= 0 && indice < _modulos.Count) Mostrar(_modulos[indice]);
        }

        private void Mostrar(Modulo m)
        {
            foreach (var otro in _modulos)
            {
                bool activo = otro == m;
                otro.Vista.Visible = activo;
                otro.Item.Activo = activo;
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
            if (_modulos.Count > 1) _modulos[1].Item.Contador = _sistema.Catalogo.Cantidad;
            if (_modulos.Count > 2) _modulos[2].Item.Contador = _sistema.TotalEnAlmacen + _sistema.TotalEnBuffer;
            if (_modulos.Count > 6) _modulos[6].Item.Contador = _sistema.Auditoria.Cantidad;
            _tarjetaEscenario.Titulo = _bufferEstatico ? "Escenario · buffer estático" : "Escenario · buffer dinámico";
            _tarjetaEscenario.Detalle = _sistema.Catalogo.Cantidad.ToString("N0") + " pedidos · " + g.CantidadVertices + " nodos";
            _tarjetaEscenario.Invalidate();
            _lblEstado.Text = $"Pedidos {_sistema.Catalogo.Cantidad:N0}   ·   Buffer {_sistema.TotalEnBuffer:N0}   ·   Almacén {_sistema.TotalEnAlmacen:N0}   ·   " +
                              $"Auditoría {_sistema.Auditoria.Cantidad:N0}   ·   Red {g.CantidadVertices} nodos, {g.CantidadAristas} tramos   ·   " +
                              $"Config: {(_rutaConfig == null ? "valores por omisión" : System.IO.Path.GetFileName(_rutaConfig))}   ·   Ctrl+K buscar · Ctrl+1…8 módulos";
        }
    }
}
