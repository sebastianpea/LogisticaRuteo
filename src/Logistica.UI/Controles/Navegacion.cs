using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Logistica.UI
{
    /// <summary>Elemento del menú lateral: icono, texto, insignia con contador y resalte del módulo activo.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class ItemNavegacion : Control
    {
        private bool _activo, _encima;
        private int _contador = -1;

        public Icono Icono { get; set; }
        public string Titulo { get; set; } = "";

        public ItemNavegacion()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            TabStop = false; // se navega con Ctrl+1…7; así el foco inicial no cae en el menú
            Height = 42;
            Margin = new Padding(0, 1, 0, 1);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.75f);
        }

        public bool Activo { get => _activo; set { _activo = value; Invalidate(); } }

        /// <summary>Número que aparece como insignia a la derecha (-1 = sin insignia).</summary>
        public int Contador { get => _contador; set { if (_contador != value) { _contador = value; Invalidate(); } } }

        protected override void OnMouseEnter(EventArgs e) { _encima = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _encima = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Ui.FondoEfectivo(this, Ui.AzulMarino));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var caja = new RectangleF(2, 1, Width - 4, Height - 2);
            if (_activo || _encima)
                using (var ruta = Ui.RectanguloRedondeado(caja, 8))
                using (var p = new SolidBrush(_activo ? Ui.Primario : Ui.AzulMarinoClaro)) g.FillPath(p, ruta);
            if (Focused && ShowFocusCues)
                using (var ruta = Ui.RectanguloRedondeado(new RectangleF(3.5f, 2.5f, Width - 7, Height - 5), 7))
                using (var l = new Pen(Color.FromArgb(140, 147, 197, 253), 1.5f)) g.DrawPath(l, ruta);

            var color = _activo ? Color.White : Color.FromArgb(203, 213, 225);
            Iconos.Dibujar(g, Icono, new RectangleF(16, (Height - 20) / 2f, 20, 20), color, 1.6f);
            using (var f = new Font(Font.FontFamily, Font.Size, _activo ? FontStyle.Bold : FontStyle.Regular))
                TextRenderer.DrawText(g, Titulo, f, new Rectangle(48, 0, Width - 48 - (_contador > 0 ? 50 : 10), Height), color,
                                      TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            if (_contador > 0)
            {
                string t = _contador > 9999 ? "9999+" : _contador.ToString("N0");
                var tam = TextRenderer.MeasureText(g, t, Ui.FuentePequena, new Size(200, 20), TextFormatFlags.NoPadding);
                int ancho = Math.Max(24, tam.Width + 14);
                var pastilla = new RectangleF(Width - ancho - 14, (Height - 20) / 2f, ancho, 20);
                using (var ruta = Ui.RectanguloRedondeado(pastilla, 10))
                using (var p = new SolidBrush(_activo ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(51, 65, 85))) g.FillPath(p, ruta);
                TextRenderer.DrawText(g, t, Ui.FuentePequena, Rectangle.Round(pastilla), Color.White,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>Tarjeta del pie del menú lateral: escenario actual y acceso a sus opciones (abrir, guardar, reiniciar…).</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class TarjetaEscenario : Control
    {
        private bool _encima;
        public string Titulo { get; set; } = "Escenario";
        public string Detalle { get; set; } = "";

        public TarjetaEscenario()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 60;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _encima = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _encima = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Ui.FondoEfectivo(this, Ui.AzulMarino));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 10))
            {
                using (var p = new SolidBrush(_encima ? Color.FromArgb(51, 65, 85) : Ui.AzulMarinoClaro)) g.FillPath(p, ruta);
                using (var l = new Pen(Color.FromArgb(51, 65, 85))) g.DrawPath(l, ruta);
            }
            using (var c = new SolidBrush(Ui.Primario)) g.FillEllipse(c, 12, (Height - 34) / 2f, 34, 34);
            Iconos.Dibujar(g, Icono.Camion, new RectangleF(19, (Height - 20) / 2f, 20, 20), Color.White, 1.5f);
            TextRenderer.DrawText(g, Titulo, Ui.FuenteNegrita, new Rectangle(56, 11, Width - 96, 18), Color.White, TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Detalle, Ui.FuentePequena, new Rectangle(56, 31, Width - 96, 18), Ui.TextoTenue, TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            Iconos.Dibujar(g, Icono.Menu, new RectangleF(Width - 38, (Height - 22) / 2f, 22, 22), Color.FromArgb(203, 213, 225));
        }
    }

    /// <summary>Campo de búsqueda con icono, texto de ayuda y atajo (Ctrl+K). Dispara <see cref="Buscar"/> al pulsar Enter.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class CampoBusqueda : Control
    {
        private readonly TextBox _texto = new TextBox { BorderStyle = BorderStyle.None, Font = Ui.Fuente, BackColor = Color.White, ForeColor = Ui.Tinta };
        private string _ayuda;
        private bool _foco;

        public event Action<string>? Buscar;

        public CampoBusqueda(string ayuda)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 40;
            Width = 340;
            _ayuda = ayuda;
            _texto.TabStop = false;
            Controls.Add(_texto);
            Click += (_, __) => _texto.Focus();
            _texto.GotFocus += (_, __) => { _foco = true; Invalidate(); };
            _texto.LostFocus += (_, __) => { _foco = false; Invalidate(); };
            _texto.TextChanged += (_, __) => Invalidate();
            _texto.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter && _texto.Text.Trim().Length > 0) { e.SuppressKeyPress = true; Buscar?.Invoke(_texto.Text.Trim()); }
                else if (e.KeyCode == Keys.Escape) { _texto.Clear(); e.SuppressKeyPress = true; }
            };
            Distribuir();
        }

        public void Enfocar() => _texto.Focus();
        public string Contenido { get => _texto.Text; set => _texto.Text = value; }

        private void Distribuir()
        {
            int alto = _texto.PreferredHeight;
            _texto.SetBounds(40, (Height - alto) / 2, Math.Max(20, Width - 40 - 74), alto);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Distribuir(); }
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Ui.FondoEfectivo(this, Color.White));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 9))
            {
                using (var p = new SolidBrush(Color.White)) g.FillPath(p, ruta);
                using (var l = new Pen(_foco ? Ui.Primario : Color.FromArgb(203, 213, 225), _foco ? 1.6f : 1f)) g.DrawPath(l, ruta);
            }
            Iconos.Dibujar(g, Icono.Buscar, new RectangleF(13, (Height - 18) / 2f, 18, 18), Ui.TextoSuave, 1.6f);
            if (_texto.Text.Length == 0 && !_foco)
                TextRenderer.DrawText(g, _ayuda, Ui.Fuente, new Rectangle(40, 0, Width - 40 - 74, Height), Ui.TextoTenue,
                                      TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var chip = new RectangleF(Width - 64, (Height - 22) / 2f, 52, 22);
            using (var ruta = Ui.RectanguloRedondeado(chip, 6)) using (var p = new SolidBrush(Ui.Neutro)) g.FillPath(p, ruta);
            TextRenderer.DrawText(g, "Ctrl K", Ui.FuentePequena, Rectangle.Round(chip), Ui.TextoSuave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
