using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Logistica.UI
{
    /// <summary>
    /// Tarjeta blanca con borde fino, esquinas redondeadas y encabezado (título y subtítulo opcionales).
    /// Es la unidad básica de composición de todas las vistas; el contenido va en <see cref="Cuerpo"/>.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class Tarjeta : Panel
    {
        private string _titulo = "";
        private string _subtitulo = "";
        public Panel Cuerpo { get; } = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, MinimumSize = new Size(24, 24) };

        /// <summary>Control opcional alineado a la derecha del encabezado (por ejemplo un botón o un contador).</summary>
        public Control? Acciones { get; private set; }

        public Tarjeta()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Margin = new Padding(0);
            Controls.Add(Cuerpo);
            AjustarRelleno();
        }

        public string Titulo { get => _titulo; set { _titulo = value ?? ""; AjustarRelleno(); Invalidate(); } }
        public string Subtitulo { get => _subtitulo; set { _subtitulo = value ?? ""; AjustarRelleno(); Invalidate(); } }

        private bool _compacta;
        /// <summary>Tarjeta delgada sin encabezado, para barras de herramientas.</summary>
        public bool Compacta { get => _compacta; set { _compacta = value; AjustarRelleno(); } }

        private int AltoEncabezado => _titulo.Length == 0 ? 0 : (_subtitulo.Length == 0 ? 44 : 62);

        private void AjustarRelleno()
        {
            Padding = _compacta ? new Padding(14, 6, 14, 6) : new Padding(16, 12 + AltoEncabezado, 16, 12);
            if (Acciones != null) PosicionarAcciones();
        }

        public void PonerAcciones(Control control)
        {
            if (Acciones != null) Controls.Remove(Acciones);
            Acciones = control;
            Controls.Add(control);
            control.BringToFront();
            PosicionarAcciones();
        }

        private void PosicionarAcciones()
        {
            if (Acciones == null) return;
            Acciones.Location = new Point(Width - Acciones.Width - 14, 10);
            Acciones.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            PosicionarAcciones();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var padre = Ui.FondoEfectivo(this, Ui.Fondo);
            e.Graphics.Clear(padre == Color.Transparent ? Ui.Fondo : padre);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 10))
            {
                using (var pincel = new SolidBrush(Color.White)) g.FillPath(pincel, ruta);
                using (var lapiz = new Pen(Ui.Borde)) g.DrawPath(lapiz, ruta);
            }
            if (_titulo.Length > 0)
            {
                TextRenderer.DrawText(g, _titulo, Ui.FuenteTitulo, new Rectangle(18, 12, Math.Max(10, Width - 36 - (Acciones?.Width ?? 0)), 24), Ui.Tinta,
                                      TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                if (_subtitulo.Length > 0)
                    TextRenderer.DrawText(g, _subtitulo, Ui.FuentePequena, new Rectangle(18, 36, Math.Max(10, Width - 36), 20), Ui.TextoSuave,
                                          TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
