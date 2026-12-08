using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Logistica.UI
{
    public enum EstiloBoton { Primario, Secundario, Peligro, Texto }

    /// <summary>
    /// Botón plano con esquinas redondeadas y estados (normal, encima, presionado, deshabilitado, con foco).
    /// Sigue siendo un <see cref="Button"/>: funciona con Click, Enabled, PerformClick y el teclado.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class BotonUi : Button
    {
        private bool _encima, _presionado;
        private EstiloBoton _estilo = EstiloBoton.Secundario;
        private Icono? _icono;

        public BotonUi()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = Ui.FuenteNegrita;
            Cursor = Cursors.Hand;
            Margin = new Padding(3, 3, 3, 3);
            Height = 34;
            MinimumSize = new Size(40, 34);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }

        public EstiloBoton Estilo { get => _estilo; set { _estilo = value; Invalidate(); } }
        public Icono? IconoBoton { get => _icono; set { _icono = value; Invalidate(); } }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var texto = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            int ancho = texto.Width + 32 + (_icono.HasValue ? 22 : 0);
            return new Size(Math.Max(ancho, MinimumSize.Width), Math.Max(34, MinimumSize.Height));
        }

        protected override void OnMouseEnter(EventArgs e) { _encima = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _encima = false; _presionado = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent) { _presionado = true; Invalidate(); base.OnMouseDown(mevent); }
        protected override void OnMouseUp(MouseEventArgs mevent) { _presionado = false; Invalidate(); base.OnMouseUp(mevent); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            var fondoPadre = Ui.FondoEfectivo(this, Ui.Fondo);
            if (fondoPadre == Color.Transparent) fondoPadre = Ui.Fondo;
            g.Clear(fondoPadre);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fondo, borde, texto;
            switch (_estilo)
            {
                case EstiloBoton.Primario:
                    fondo = _presionado ? Color.FromArgb(30, 64, 175) : _encima ? Ui.PrimarioOscuro : Ui.Primario;
                    borde = fondo; texto = Color.White; break;
                case EstiloBoton.Peligro:
                    fondo = _presionado ? Color.FromArgb(185, 28, 28) : _encima ? Color.FromArgb(220, 38, 38) : Color.White;
                    borde = Color.FromArgb(252, 165, 165); texto = _encima || _presionado ? Color.White : Color.FromArgb(185, 28, 28); break;
                case EstiloBoton.Texto:
                    fondo = _presionado ? Color.FromArgb(226, 232, 240) : _encima ? Ui.Neutro : fondoPadre;
                    borde = fondo; texto = Ui.Primario; break;
                default:
                    fondo = _presionado ? Color.FromArgb(226, 232, 240) : _encima ? Color.FromArgb(248, 250, 252) : Color.White;
                    borde = _encima ? Color.FromArgb(148, 163, 184) : Color.FromArgb(203, 213, 225); texto = Ui.Tinta; break;
            }
            if (!Enabled)
            {
                fondo = _estilo == EstiloBoton.Primario ? Color.FromArgb(203, 213, 225) : Color.FromArgb(248, 250, 252);
                borde = Color.FromArgb(226, 232, 240); texto = Color.FromArgb(148, 163, 184);
            }

            var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            using (var ruta = Ui.RectanguloRedondeado(r, 7))
            {
                using (var pincel = new SolidBrush(fondo)) g.FillPath(pincel, ruta);
                using (var lapiz = new Pen(borde)) g.DrawPath(lapiz, ruta);
            }
            if (Focused && ShowFocusCues)
            {
                using (var ruta = Ui.RectanguloRedondeado(new RectangleF(2.5f, 2.5f, Width - 6, Height - 6), 5))
                using (var lapiz = new Pen(Color.FromArgb(120, Ui.Primario), 1.5f)) g.DrawPath(lapiz, ruta);
            }

            var area = new Rectangle(0, 0, Width, Height);
            if (_icono.HasValue)
            {
                var tam = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                int total = 16 + 6 + tam.Width;
                int x = (Width - total) / 2;
                Iconos.Dibujar(g, _icono.Value, new RectangleF(x, (Height - 16) / 2f, 16, 16), texto, 1.6f);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(x + 22, 0, tam.Width + 4, Height), texto,
                                      TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, area, texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
