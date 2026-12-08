using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Logistica.UI
{
    /// <summary>Iconos de la aplicación.</summary>
    public enum Icono
    {
        Resumen, Pedidos, Almacen, Red, Ordenar, Auditoria, Banco, Buscar, Camion, Ok, Error, Info, Alerta, Mas, Menu
    }

    /// <summary>
    /// Iconos de línea dibujados con GDI+ sobre una cuadrícula de 24 × 24: no dependen de ninguna fuente ni archivo de imagen,
    /// se ven nítidos a cualquier escala (DPI) y toman el color que se les indique.
    /// </summary>
    public static class Iconos
    {
        public static void Dibujar(Graphics g, Icono icono, RectangleF area, Color color, float grosor = 1.7f)
        {
            var estado = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float escala = Math.Min(area.Width, area.Height) / 24f;
            g.TranslateTransform(area.X + (area.Width - 24f * escala) / 2f, area.Y + (area.Height - 24f * escala) / 2f);
            g.ScaleTransform(escala, escala);
            using (var lapiz = new Pen(color, grosor) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var relleno = new SolidBrush(color))
            {
                Trazar(g, icono, lapiz, relleno);
            }
            g.Restore(estado);
        }

        private static void Rect(Graphics g, Pen p, float x, float y, float w, float h, float r)
        {
            using (var ruta = Ui.RectanguloRedondeado(new RectangleF(x, y, w, h), r))
                g.DrawPath(p, ruta);
        }

        private static void Trazar(Graphics g, Icono icono, Pen p, Brush b)
        {
            switch (icono)
            {
                case Icono.Resumen: // cuatro mosaicos
                    Rect(g, p, 3.5f, 3.5f, 7f, 7f, 1.6f); Rect(g, p, 13.5f, 3.5f, 7f, 4.5f, 1.6f);
                    Rect(g, p, 3.5f, 13.5f, 7f, 7f, 1.6f); Rect(g, p, 13.5f, 11f, 7f, 9.5f, 1.6f);
                    break;
                case Icono.Pedidos: // caja con cinta
                    g.DrawPolygon(p, new[] { new PointF(12, 3), new PointF(20.5f, 7.5f), new PointF(20.5f, 16.5f), new PointF(12, 21), new PointF(3.5f, 16.5f), new PointF(3.5f, 7.5f) });
                    g.DrawLine(p, 3.5f, 7.5f, 12, 12); g.DrawLine(p, 20.5f, 7.5f, 12, 12); g.DrawLine(p, 12, 12, 12, 21);
                    break;
                case Icono.Almacen: // bodega
                    g.DrawPolygon(p, new[] { new PointF(3, 10), new PointF(12, 3.5f), new PointF(21, 10), new PointF(21, 20.5f), new PointF(3, 20.5f) });
                    g.DrawRectangle(p, 8.5f, 13.5f, 7, 7);
                    break;
                case Icono.Red: // grafo de tres nodos
                    g.DrawLine(p, 7.5f, 7.5f, 16.5f, 9); g.DrawLine(p, 7.5f, 8, 10.5f, 16); g.DrawLine(p, 16.5f, 10, 12.5f, 16);
                    g.DrawEllipse(p, 3.5f, 3.5f, 6, 6); g.DrawEllipse(p, 14.5f, 6, 6, 6); g.DrawEllipse(p, 8.5f, 15, 6, 6);
                    break;
                case Icono.Ordenar: // barras descendentes
                    g.DrawLine(p, 4, 6, 20, 6); g.DrawLine(p, 4, 12, 15, 12); g.DrawLine(p, 4, 18, 10, 18);
                    break;
                case Icono.Auditoria: // reloj con flecha de deshacer
                    g.DrawArc(p, 4, 4, 16, 16, 20, 300);
                    g.DrawLine(p, 12, 8, 12, 12.5f); g.DrawLine(p, 12, 12.5f, 15, 14.5f);
                    g.DrawLine(p, 4.2f, 5.5f, 4.4f, 10); g.DrawLine(p, 4.4f, 10, 8.8f, 9.4f);
                    break;
                case Icono.Banco: // cronómetro
                    g.DrawEllipse(p, 4, 6, 16, 16); g.DrawLine(p, 9.5f, 2.5f, 14.5f, 2.5f);
                    g.DrawLine(p, 12, 14, 15.5f, 10.5f); g.DrawLine(p, 12, 6, 12, 3);
                    break;
                case Icono.Buscar:
                    g.DrawEllipse(p, 4, 4, 11.5f, 11.5f); g.DrawLine(p, 13.6f, 13.6f, 20, 20);
                    break;
                case Icono.Camion:
                    g.DrawRectangle(p, 2.5f, 6.5f, 11.5f, 9.5f);
                    g.DrawLines(p, new[] { new PointF(14, 9.5f), new PointF(18, 9.5f), new PointF(21.5f, 13), new PointF(21.5f, 16), new PointF(14, 16) });
                    g.DrawEllipse(p, 5, 15.5f, 4, 4); g.DrawEllipse(p, 15.5f, 15.5f, 4, 4);
                    break;
                case Icono.Ok:
                    g.DrawEllipse(p, 3, 3, 18, 18); g.DrawLines(p, new[] { new PointF(8, 12.5f), new PointF(11, 15.5f), new PointF(16.5f, 9) });
                    break;
                case Icono.Error:
                    g.DrawEllipse(p, 3, 3, 18, 18); g.DrawLine(p, 8.7f, 8.7f, 15.3f, 15.3f); g.DrawLine(p, 15.3f, 8.7f, 8.7f, 15.3f);
                    break;
                case Icono.Info:
                    g.DrawEllipse(p, 3, 3, 18, 18); g.DrawLine(p, 12, 11, 12, 16.5f); g.FillEllipse(b, 11f, 7f, 2f, 2f);
                    break;
                case Icono.Alerta:
                    g.DrawPolygon(p, new[] { new PointF(12, 3.5f), new PointF(21.5f, 20), new PointF(2.5f, 20) });
                    g.DrawLine(p, 12, 9.5f, 12, 14.5f); g.FillEllipse(b, 11f, 16.3f, 2f, 2f);
                    break;
                case Icono.Mas:
                    g.DrawLine(p, 12, 5, 12, 19); g.DrawLine(p, 5, 12, 19, 12);
                    break;
                case Icono.Menu:
                    g.FillEllipse(b, 4f, 10.5f, 3f, 3f); g.FillEllipse(b, 10.5f, 10.5f, 3f, 3f); g.FillEllipse(b, 17f, 10.5f, 3f, 3f);
                    break;
            }
        }

        public static Bitmap Mapa(Icono icono, int lado, Color color)
        {
            var bmp = new Bitmap(lado, lado);
            using (var g = Graphics.FromImage(bmp))
                Dibujar(g, icono, new RectangleF(0, 0, lado, lado), color);
            return bmp;
        }

        /// <summary>Icono de la aplicación (barra de título y barra de tareas): camión blanco sobre azul marino, dibujado al vuelo.</summary>
        public static Icon IconoAplicacion()
        {
            const int lado = 64;
            using (var bmp = new Bitmap(lado, lado))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var ruta = Ui.RectanguloRedondeado(new RectangleF(1, 1, lado - 2, lado - 2), 14))
                    using (var fondo = new SolidBrush(Ui.AzulMarino))
                        g.FillPath(fondo, ruta);
                    Dibujar(g, Icono.Camion, new RectangleF(10, 10, 44, 44), Color.White, 1.9f);
                }
                // Un solo icono por ejecución: el sistema lo libera al cerrar la aplicación
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
