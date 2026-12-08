using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Logistica.UI
{
    public enum TipoToast { Exito, Info, Error }

    /// <summary>
    /// Aviso emergente en la esquina inferior derecha de la ventana. No bloquea el trabajo (a diferencia de MessageBox)
    /// y desaparece solo; los errores de validación duran más para que se alcancen a leer.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public sealed class Toast : Control
    {
        private static readonly List<Toast> Activos = new List<Toast>();
        private readonly TipoToast _tipo;
        private readonly string _mensaje;
        private readonly Timer _reloj = new Timer();

        private Toast(string mensaje, TipoToast tipo)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            _mensaje = mensaje;
            _tipo = tipo;
            Font = Ui.Fuente;
            Cursor = Cursors.Hand;
            Click += (_, __) => Cerrar();
            _reloj.Interval = tipo == TipoToast.Error ? 7000 : 3500;
            _reloj.Tick += (_, __) => Cerrar();
        }

        public static void Mostrar(Control origen, string mensaje, TipoToast tipo = TipoToast.Info)
        {
            var form = origen.FindForm();
            if (form == null || form.IsDisposed) return;
            if (form.InvokeRequired) { form.BeginInvoke(new Action(() => Mostrar(form, mensaje, tipo))); return; }

            var t = new Toast(mensaje, tipo);
            const int ancho = 380;
            var texto = TextRenderer.MeasureText(mensaje, t.Font, new Size(ancho - 78, 400), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            t.Size = new Size(ancho, Math.Max(56, texto.Height + 24));
            Activos.Add(t);
            form.Controls.Add(t);
            t.BringToFront();
            Acomodar(form);
            t._reloj.Start();
        }

        private static void Acomodar(Form form)
        {
            int y = form.ClientSize.Height - 40; // por encima de la barra de estado
            foreach (var t in Activos.ToArray())
            {
                if (t.IsDisposed || t.Parent != form) continue;
                y -= t.Height + 10;
                t.Location = new Point(form.ClientSize.Width - t.Width - 22, y);
            }
        }

        private void Cerrar()
        {
            _reloj.Stop();
            var padre = Parent as Form;
            Activos.Remove(this);
            Parent?.Controls.Remove(this);
            _reloj.Dispose();
            Dispose();
            if (padre != null && !padre.IsDisposed) Acomodar(padre);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(0, 0, Width, Height), 10)) Region = new Region(ruta);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.FondoEfectivo(this, Ui.Fondo));
            Color acento = _tipo == TipoToast.Exito ? Ui.Exito : _tipo == TipoToast.Error ? Ui.Alerta : Ui.Primario;
            Color suave = _tipo == TipoToast.Exito ? Ui.ExitoSuave : _tipo == TipoToast.Error ? Ui.AlertaSuave : Ui.PrimarioSuave;
            var icono = _tipo == TipoToast.Exito ? Icono.Ok : _tipo == TipoToast.Error ? Icono.Alerta : Icono.Info;

            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 10))
            {
                using (var p = new SolidBrush(Color.White)) g.FillPath(p, ruta);
                using (var l = new Pen(Color.FromArgb(203, 213, 225))) g.DrawPath(l, ruta);
            }
            using (var circulo = new SolidBrush(suave)) g.FillEllipse(circulo, 14, (Height - 32) / 2f, 32, 32);
            Iconos.Dibujar(g, icono, new RectangleF(21, (Height - 18) / 2f, 18, 18), acento, 1.6f);
            TextRenderer.DrawText(g, _mensaje, Font, new Rectangle(58, 8, Width - 78, Height - 16), Ui.Tinta,
                                  TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }
}
