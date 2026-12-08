using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Logistica.UI
{
    /// <summary>
    /// Pestañas con estilo moderno: encabezado de texto con subrayado azul en la activa y contenido debajo.
    /// Reemplaza al TabControl estándar (que no se puede aplanar bien en WinForms).
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class Pestanas : Control
    {
        private sealed class Pagina { public string Titulo = ""; public Control Contenido = null!; public Rectangle Zona; }

        private readonly List<Pagina> _paginas = new List<Pagina>();
        private readonly Panel _area = new Panel { BackColor = Ui.Fondo };
        private int _activa = -1;
        private int _hover = -1;

        public event EventHandler? PestanaCambiada;

        public Pestanas()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Controls.Add(_area);
            BackColor = Ui.Fondo;
            Font = Ui.FuenteNegrita;
            Cursor = Cursors.Default;
        }

        public int AltoEncabezado { get; set; } = 44;
        public int Seleccionada { get => _activa; set { if (value >= 0 && value < _paginas.Count) Activar(value); } }

        public void Agregar(string titulo, Control contenido)
        {
            contenido.Dock = DockStyle.Fill;
            contenido.Visible = false;
            _area.Controls.Add(contenido);
            _paginas.Add(new Pagina { Titulo = titulo, Contenido = contenido });
            if (_activa < 0) Activar(0); else Invalidate();
        }

        private void Activar(int indice)
        {
            _activa = indice;
            for (int i = 0; i < _paginas.Count; i++) _paginas[i].Contenido.Visible = i == indice;
            Invalidate();
            PestanaCambiada?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            _area.SetBounds(0, AltoEncabezado, Width, Math.Max(0, Height - AltoEncabezado));
        }

        private void MedirZonas()
        {
            int x = 4;
            foreach (var p in _paginas)
            {
                int ancho = TextRenderer.MeasureText(p.Titulo, Font, new Size(int.MaxValue, 40), TextFormatFlags.NoPadding).Width + 32;
                p.Zona = new Rectangle(x, 0, ancho, AltoEncabezado - 2);
                x += ancho + 4;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < _paginas.Count; i++) if (_paginas[i].Zona.Contains(e.Location)) h = i;
            if (h != _hover) { _hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            for (int i = 0; i < _paginas.Count; i++) if (_paginas[i].Zona.Contains(e.Location) && i != _activa) { Activar(i); break; }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.Fondo);
            MedirZonas();
            using (var l = new Pen(Ui.Borde)) g.DrawLine(l, 0, AltoEncabezado - 2, Width, AltoEncabezado - 2);
            for (int i = 0; i < _paginas.Count; i++)
            {
                var p = _paginas[i];
                bool activa = i == _activa;
                var color = activa ? Ui.Primario : i == _hover ? Ui.Tinta : Ui.TextoSuave;
                TextRenderer.DrawText(g, p.Titulo, Font, p.Zona, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (activa)
                    using (var b = new SolidBrush(Ui.Primario)) g.FillRectangle(b, p.Zona.X + 8, AltoEncabezado - 4, p.Zona.Width - 16, 3);
            }
        }
    }

    /// <summary>Barra de progreso plana con esquinas redondeadas. Value/Maximum como la estándar; Indeterminado anima una franja.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class BarraProgresoUi : Control
    {
        private int _valor, _maximo = 100;
        private bool _indeterminado;
        private readonly Timer _reloj = new Timer { Interval = 30 };
        private float _fase;

        public BarraProgresoUi()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 10;
            Width = 260;
            _reloj.Tick += (_, __) => { _fase = (_fase + 0.02f) % 1f; Invalidate(); };
        }

        public int Maximum { get => _maximo; set { _maximo = Math.Max(1, value); Invalidate(); } }
        public int Value { get => _valor; set { _valor = Math.Max(0, Math.Min(_maximo, value)); Invalidate(); } }
        public bool Indeterminado
        {
            get => _indeterminado;
            set { _indeterminado = value; if (value) _reloj.Start(); else _reloj.Stop(); Invalidate(); }
        }

        protected override void Dispose(bool disposing) { if (disposing) _reloj.Dispose(); base.Dispose(disposing); }
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Ui.FondoEfectivo(this, Ui.Fondo));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var pista = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var ruta = Ui.RectanguloRedondeado(pista, Height / 2f)) using (var b = new SolidBrush(Color.FromArgb(226, 232, 240))) g.FillPath(b, ruta);
            RectangleF relleno;
            if (_indeterminado) { float w = pista.Width * 0.3f; relleno = new RectangleF((pista.Width + w) * _fase - w, 0, w, pista.Height); relleno.Intersect(pista); }
            else relleno = new RectangleF(0, 0, pista.Width * _valor / _maximo, pista.Height);
            if (relleno.Width > 2)
                using (var ruta = Ui.RectanguloRedondeado(relleno, Height / 2f)) using (var b = new SolidBrush(Ui.Primario)) g.FillPath(b, ruta);
        }
    }

    /// <summary>Selector segmentado (botones unidos, uno activo), ideal para elegir entre pocas opciones como el almacén.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class Segmentado : Control
    {
        private readonly List<string> _opciones = new List<string>();
        private int _indice = -1, _hover = -1;

        public event EventHandler? SeleccionCambiada;

        public Segmentado()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 36;
            Font = Ui.FuenteNegrita;
            Cursor = Cursors.Hand;
            Margin = new Padding(3);
        }

        public void PonerOpciones(IEnumerable<string> opciones)
        {
            _opciones.Clear();
            _opciones.AddRange(opciones);
            int ancho = 8;
            foreach (var o in _opciones) ancho += TextRenderer.MeasureText(o, Font, new Size(int.MaxValue, 30), TextFormatFlags.NoPadding).Width + 36;
            Width = ancho;
            Invalidate();
        }

        public int Indice
        {
            get => _indice;
            set { if (_indice != value) { _indice = value; Invalidate(); SeleccionCambiada?.Invoke(this, EventArgs.Empty); } }
        }

        private Rectangle Zona(int i)
        {
            int x = 4;
            for (int k = 0; k < i; k++) x += TextRenderer.MeasureText(_opciones[k], Font, new Size(int.MaxValue, 30), TextFormatFlags.NoPadding).Width + 36;
            int w = TextRenderer.MeasureText(_opciones[i], Font, new Size(int.MaxValue, 30), TextFormatFlags.NoPadding).Width + 36;
            return new Rectangle(x, 4, w, Height - 8);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < _opciones.Count; i++) if (Zona(i).Contains(e.Location)) h = i;
            if (h != _hover) { _hover = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            for (int i = 0; i < _opciones.Count; i++) if (Zona(i).Contains(e.Location)) { Indice = i; break; }
            base.OnMouseDown(e);
        }
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Ui.FondoEfectivo(this, Color.White));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 9)) using (var b = new SolidBrush(Ui.Neutro)) g.FillPath(b, ruta);
            for (int i = 0; i < _opciones.Count; i++)
            {
                var z = Zona(i);
                bool activa = i == _indice;
                if (activa)
                {
                    using (var ruta = Ui.RectanguloRedondeado(z, 7)) using (var b = new SolidBrush(Color.White)) g.FillPath(b, ruta);
                    using (var ruta = Ui.RectanguloRedondeado(z, 7)) using (var l = new Pen(Color.FromArgb(203, 213, 225))) g.DrawPath(l, ruta);
                }
                TextRenderer.DrawText(g, _opciones[i], Font, z, activa ? Ui.Primario : i == _hover ? Ui.Tinta : Ui.TextoSuave,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
