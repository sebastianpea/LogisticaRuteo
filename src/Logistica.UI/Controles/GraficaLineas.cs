using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Logistica.Estructuras;

namespace Logistica.UI
{
    /// <summary>
    /// Gráfica de líneas dibujada con GDI+ (en .NET 8 no viene el control Chart de .NET Framework).
    /// Muestra una serie por algoritmo: eje X = tamaño n, eje Y = tiempo o comparaciones.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class GraficaLineas : PanelDobleBuffer
    {
        private sealed class Serie
        {
            public string Nombre = "";
            public Color Color;
            public bool Punteada;
            public ArregloDinamico<PointF> Puntos = new ArregloDinamico<PointF>();
        }

        private static readonly Color[] Paleta =
        {
            Color.FromArgb(15, 118, 110), Color.FromArgb(234, 88, 12), Color.FromArgb(37, 99, 235),
            Color.FromArgb(147, 51, 234), Color.FromArgb(220, 38, 38), Color.FromArgb(100, 116, 139)
        };

        private readonly ArregloDinamico<Serie> _series = new ArregloDinamico<Serie>();

        public string Titulo { get; set; } = "";
        public string EtiquetaX { get; set; } = "n (elementos)";
        public string EtiquetaY { get; set; } = "ms";
        /// <summary>Escala logarítmica en Y: útil cuando un algoritmo cuadrático aplasta a los demás.</summary>
        public bool EscalaLogaritmica { get; set; }

        public void Limpiar()
        {
            _series.Limpiar();
            Invalidate();
        }

        public void AgregarSerie(string nombre, ArregloDinamico<PointF> puntos, bool punteada = false)
        {
            var s = new Serie { Nombre = nombre, Color = Paleta[_series.Cantidad % Paleta.Length], Punteada = punteada };
            foreach (var p in puntos) s.Puntos.Agregar(p);
            _series.Agregar(s);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var area = new Rectangle(70, 36, Math.Max(10, Width - 230), Math.Max(10, Height - 86));

            using var fuente = new Font("Segoe UI", 8.5f);
            using var fuenteTitulo = new Font("Segoe UI Semibold", 10f);
            using var lapizEje = new Pen(Color.FromArgb(148, 163, 184));
            using var lapizGuia = new Pen(Color.FromArgb(226, 232, 240));

            g.DrawString(Titulo, fuenteTitulo, Brushes.Black, 10, 8);
            if (_series.EstaVacio)
            {
                g.DrawString("Ejecuta el banco de pruebas para ver la gráfica.", fuente, Brushes.Gray, area.Left, area.Top + 20);
                return;
            }

            // Rango de los datos
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (var s in _series)
                foreach (var p in s.Puntos)
                {
                    minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                    double y = Transformar(p.Y);
                    minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                }
            if (!EscalaLogaritmica) minY = 0;
            if (Math.Abs(maxX - minX) < 1e-9) maxX = minX + 1;
            if (Math.Abs(maxY - minY) < 1e-9) maxY = minY + 1;

            // Rejilla y etiquetas de Y
            for (int i = 0; i <= 5; i++)
            {
                float y = area.Bottom - i * area.Height / 5f;
                g.DrawLine(lapizGuia, area.Left, y, area.Right, y);
                double valor = minY + i * (maxY - minY) / 5;
                if (EscalaLogaritmica) valor = Math.Pow(10, valor);
                g.DrawString(Formatear(valor), fuente, Brushes.DimGray, 4, y - 7);
            }
            g.DrawLine(lapizEje, area.Left, area.Bottom, area.Right, area.Bottom);
            g.DrawLine(lapizEje, area.Left, area.Top, area.Left, area.Bottom);
            g.DrawString(EtiquetaY + (EscalaLogaritmica ? " (escala log)" : ""), fuente, Brushes.DimGray, area.Left, area.Top - 16);
            g.DrawString(EtiquetaX, fuente, Brushes.DimGray, area.Left + area.Width / 2f - 30, area.Bottom + 22);

            // Series
            int indiceLeyenda = 0;
            var marcasX = new ArregloDinamico<float>();
            foreach (var s in _series)
            {
                using var lapiz = new Pen(s.Color, 2.2f);
                if (s.Punteada) lapiz.DashStyle = DashStyle.Dash;
                using var pincel = new SolidBrush(s.Color);
                PointF? anterior = null;
                foreach (var p in s.Puntos)
                {
                    float x = (float)(area.Left + (p.X - minX) / (maxX - minX) * area.Width);
                    float y = (float)(area.Bottom - (Transformar(p.Y) - minY) / (maxY - minY) * area.Height);
                    if (anterior.HasValue) g.DrawLine(lapiz, anterior.Value, new PointF(x, y));
                    g.FillEllipse(pincel, x - 3.5f, y - 3.5f, 7, 7);
                    anterior = new PointF(x, y);
                    if (marcasX.BuscarIndice(m => Math.Abs(m - x) < 1) < 0)
                    {
                        marcasX.Agregar(x);
                        g.DrawString(p.X.ToString("N0"), fuente, Brushes.DimGray, x - 18, area.Bottom + 4);
                    }
                }
                // Leyenda
                float ly = area.Top + indiceLeyenda * 20;
                g.DrawLine(lapiz, area.Right + 14, ly + 8, area.Right + 36, ly + 8);
                g.DrawString(s.Nombre, fuente, Brushes.Black, area.Right + 40, ly);
                indiceLeyenda++;
            }
        }

        private double Transformar(double y) => EscalaLogaritmica ? Math.Log10(Math.Max(y, 1e-3)) : y;

        private static string Formatear(double v) =>
            v >= 1_000_000 ? (v / 1_000_000).ToString("0.#") + " M" :
            v >= 1_000 ? (v / 1_000).ToString("0.#") + " k" :
            v >= 10 ? v.ToString("0") : v.ToString("0.##");
    }
}
