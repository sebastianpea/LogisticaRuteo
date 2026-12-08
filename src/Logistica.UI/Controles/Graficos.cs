using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Logistica.UI
{
    /// <summary>Mosaico de indicador (KPI): icono en círculo de color, cifra grande, título y una línea de detalle.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class IndicadorTile : Control
    {
        private string _titulo = "", _valor = "", _detalle = "";
        private Icono _icono = Icono.Info;
        private Color _color = Ui.Primario, _colorSuave = Ui.PrimarioSuave, _colorDetalle = Ui.TextoSuave;

        public IndicadorTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Margin = new Padding(0);
            Height = 108;
        }

        public void Poner(string titulo, string valor, string detalle, Icono icono, Color color, Color suave, Color? colorDetalle = null)
        {
            _titulo = titulo; _valor = valor; _detalle = detalle; _icono = icono; _color = color; _colorSuave = suave;
            _colorDetalle = colorDetalle ?? Ui.TextoSuave;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Ui.FondoEfectivo(this, Ui.Fondo));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 10))
            {
                using (var p = new SolidBrush(Color.White)) g.FillPath(p, ruta);
                using (var l = new Pen(Ui.Borde)) g.DrawPath(l, ruta);
            }
            using (var c = new SolidBrush(_colorSuave)) g.FillEllipse(c, Width - 58, 16, 40, 40);
            Iconos.Dibujar(g, _icono, new RectangleF(Width - 49, 25, 22, 22), _color, 1.7f);
            TextRenderer.DrawText(g, _titulo, Ui.FuentePequena, new Rectangle(18, 16, Width - 80, 18), Ui.TextoSuave, TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            using (var f = new Font("Segoe UI Semibold", 22f))
                TextRenderer.DrawText(g, _valor, f, new Rectangle(16, 34, Width - 70, 40), Ui.Tinta, TextFormatFlags.Left | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, _detalle, Ui.FuentePequena, new Rectangle(18, Height - 30, Width - 32, 18), _colorDetalle, TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Elemento de una gráfica: etiqueta, valor y color.</summary>
    public sealed class DatoGrafica
    {
        public string Etiqueta { get; }
        public double Valor { get; }
        public Color Color { get; }
        public string Texto { get; }
        public DatoGrafica(string etiqueta, double valor, Color color, string? texto = null)
        {
            Etiqueta = etiqueta; Valor = valor; Color = color; Texto = texto ?? valor.ToString("N0");
        }
    }

    /// <summary>Barras horizontales con etiqueta a la izquierda y valor a la derecha.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class BarrasHorizontales : Control
    {
        private readonly List<DatoGrafica> _datos = new List<DatoGrafica>();
        public double Maximo { get; set; }

        public BarrasHorizontales()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public void Poner(IEnumerable<DatoGrafica> datos)
        {
            _datos.Clear();
            _datos.AddRange(datos);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_datos.Count == 0) return;
            double max = Maximo > 0 ? Maximo : 1;
            if (Maximo <= 0) foreach (var d in _datos) max = Math.Max(max, d.Valor);
            int ancho = 170, derecha = 64;
            int paso = Math.Min(40, Math.Max(26, Height / _datos.Count));
            int y = Math.Max(0, (Height - paso * _datos.Count) / 2);
            foreach (var d in _datos)
            {
                TextRenderer.DrawText(g, d.Etiqueta, Ui.Fuente, new Rectangle(0, y, ancho - 8, paso), Ui.Tinta, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                var pista = new RectangleF(ancho, y + paso / 2f - 6, Math.Max(10, Width - ancho - derecha), 12);
                using (var ruta = Ui.RectanguloRedondeado(pista, 6)) using (var p = new SolidBrush(Ui.Neutro)) g.FillPath(p, ruta);
                float relleno = (float)(pista.Width * Math.Min(1.0, d.Valor / max));
                if (d.Valor > 0)
                    using (var ruta = Ui.RectanguloRedondeado(new RectangleF(pista.X, pista.Y, Math.Max(12, relleno), pista.Height), 6)) using (var p = new SolidBrush(d.Color)) g.FillPath(p, ruta);
                TextRenderer.DrawText(g, d.Texto, Ui.FuenteNegrita, new Rectangle(Width - derecha + 6, y, derecha - 6, paso), Ui.Tinta, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                y += paso;
            }
        }
    }

    /// <summary>Gráfica de dona con el total al centro y leyenda a la derecha.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class Dona : Control
    {
        private readonly List<DatoGrafica> _datos = new List<DatoGrafica>();
        public string TextoCentro { get; set; } = "";
        public string SubtextoCentro { get; set; } = "";

        public Dona()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public void Poner(IEnumerable<DatoGrafica> datos)
        {
            _datos.Clear();
            _datos.AddRange(datos);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            double total = 0;
            foreach (var d in _datos) total += d.Valor;
            int lado = Math.Max(60, Math.Min(Height - 8, (int)(Width * 0.46)));
            var caja = new Rectangle(4, (Height - lado) / 2, lado, lado);
            float grosor = lado * 0.17f;
            var arco = new RectangleF(caja.X + grosor / 2, caja.Y + grosor / 2, caja.Width - grosor, caja.Height - grosor);
            using (var pista = new Pen(Ui.Neutro, grosor)) g.DrawEllipse(pista, arco);
            if (total > 0)
            {
                float inicio = -90f;
                foreach (var d in _datos)
                {
                    if (d.Valor <= 0) continue;
                    float barrido = (float)(d.Valor / total * 360.0);
                    using (var lapiz = new Pen(d.Color, grosor) { LineJoin = LineJoin.Round })
                        g.DrawArc(lapiz, arco, inicio, Math.Max(0.6f, barrido - (_datos.Count > 1 ? 1.5f : 0f)));
                    inicio += barrido;
                }
            }
            using (var f = new Font("Segoe UI Semibold", 18f))
                TextRenderer.DrawText(g, TextoCentro, f, new Rectangle(caja.X, caja.Y + lado / 2 - 22, lado, 28), Ui.Tinta, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, SubtextoCentro, Ui.FuentePequena, new Rectangle(caja.X, caja.Y + lado / 2 + 8, lado, 18), Ui.TextoSuave, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);

            int x = caja.Right + 24, y = Math.Max(4, (Height - _datos.Count * 26) / 2);
            foreach (var d in _datos)
            {
                using (var c = new SolidBrush(d.Color)) g.FillEllipse(c, x, y + 8, 10, 10);
                TextRenderer.DrawText(g, d.Etiqueta, Ui.Fuente, new Rectangle(x + 18, y, Math.Max(10, Width - x - 70), 26), Ui.Tinta, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, d.Texto, Ui.FuenteNegrita, new Rectangle(Width - 56, y, 52, 26), Ui.Tinta, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                y += 26;
            }
        }
    }
}
