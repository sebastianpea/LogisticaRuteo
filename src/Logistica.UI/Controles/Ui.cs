using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Logistica.UI
{
    /// <summary>Cada módulo implementa esta interfaz para volver a pintar sus datos cuando el sistema cambia.</summary>
    public interface IVistaModulo
    {
        void Refrescar();
    }

    /// <summary>Panel con doble búfer: evita el parpadeo al dibujar el grafo y las gráficas.</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class PanelDobleBuffer : Panel
    {
        public PanelDobleBuffer()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
        }
    }

    /// <summary>
    /// Sistema de diseño de la aplicación: paleta, tipografía y fábrica de controles con un estilo común
    /// (así cada vista se arma con piezas coherentes y no repite código de estilo).
    /// </summary>
    public static class Ui
    {
        // ---- Paleta: azul marino (navegación), azul de acción, gris claro de fondo y naranja de resalte ----
        public static readonly Color AzulMarino = Color.FromArgb(15, 23, 42);
        public static readonly Color AzulMarinoClaro = Color.FromArgb(30, 41, 59);
        public static readonly Color Primario = Color.FromArgb(37, 99, 235);
        public static readonly Color PrimarioOscuro = Color.FromArgb(29, 78, 216);
        public static readonly Color PrimarioSuave = Color.FromArgb(219, 234, 254);
        public static readonly Color Acento = Color.FromArgb(234, 88, 12);
        public static readonly Color AcentoSuave = Color.FromArgb(255, 237, 213);
        public static readonly Color Fondo = Color.FromArgb(244, 246, 249);
        public static readonly Color Borde = Color.FromArgb(226, 232, 240);
        public static readonly Color Tinta = Color.FromArgb(15, 23, 42);
        public static readonly Color TextoSuave = Color.FromArgb(100, 116, 139);
        public static readonly Color TextoTenue = Color.FromArgb(148, 163, 184);
        public static readonly Color Exito = Color.FromArgb(22, 163, 74);
        public static readonly Color ExitoSuave = Color.FromArgb(220, 252, 231);
        public static readonly Color Alerta = Color.FromArgb(220, 38, 38);
        public static readonly Color AlertaSuave = Color.FromArgb(254, 226, 226);
        public static readonly Color Aviso = Color.FromArgb(217, 119, 6);
        public static readonly Color AvisoSuave = Color.FromArgb(254, 243, 199);
        public static readonly Color Neutro = Color.FromArgb(241, 245, 249);

        // ---- Tipografía ----
        public static readonly Font Fuente = new Font("Segoe UI", 9.5f);
        public static readonly Font FuenteNegrita = new Font("Segoe UI Semibold", 9.5f);
        public static readonly Font FuenteTitulo = new Font("Segoe UI Semibold", 11f);
        public static readonly Font FuentePequena = new Font("Segoe UI", 8.5f);
        public static readonly Font FuenteMono = new Font("Consolas", 9.5f);

        /// <summary>Rectángulo con esquinas redondeadas (para tarjetas, botones, insignias).</summary>
        public static GraphicsPath RectanguloRedondeado(RectangleF r, float radio)
        {
            var ruta = new GraphicsPath();
            float d = Math.Max(0.1f, Math.Min(radio * 2f, Math.Min(r.Width, r.Height)));
            ruta.AddArc(r.X, r.Y, d, d, 180, 90);
            ruta.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            ruta.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            ruta.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            ruta.CloseFigure();
            return ruta;
        }

        /// <summary>Color de fondo real de un control: sube por los padres hasta encontrar uno que no sea transparente.</summary>
        public static Color FondoEfectivo(Control? c, Color porOmision)
        {
            for (var p = c?.Parent; p != null; p = p.Parent)
                if (p.BackColor.A == 255 && p.BackColor != Color.Transparent) return p.BackColor;
            return porOmision;
        }

        // ================================ avisos ================================

        /// <summary>Ejecuta una acción de la interfaz y muestra cualquier error de validación sin cerrar la aplicación.</summary>
        public static void Ejecutar(Control dueño, Action accion)
        {
            try
            {
                accion();
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.IO.IOException
                                        || ex is System.Collections.Generic.KeyNotFoundException || ex is FormatException
                                        || ex is UnauthorizedAccessException || ex is System.Text.Json.JsonException)
            {
                Toast.Mostrar(dueño, ex.Message, TipoToast.Error);
            }
        }

        /// <summary>Aviso breve que no bloquea el trabajo (reemplaza a las ventanas de “Aceptar”).</summary>
        public static void Informar(Control origen, string mensaje, TipoToast tipo = TipoToast.Exito) => Toast.Mostrar(origen, mensaje, tipo);

        /// <summary>Pregunta de confirmación (solo para acciones que lo ameritan).</summary>
        public static bool Confirmar(Control origen, string mensaje, string titulo) =>
            MessageBox.Show(origen.FindForm(), mensaje, titulo, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

        // ================================ controles ================================

        public static Button Boton(string texto, EventHandler alPulsar, bool principal = false)
        {
            var b = new BotonUi { Text = texto, Estilo = principal ? EstiloBoton.Primario : EstiloBoton.Secundario };
            b.Click += alPulsar;
            return b;
        }

        public static Button BotonPeligro(string texto, EventHandler alPulsar)
        {
            var b = new BotonUi { Text = texto, Estilo = EstiloBoton.Peligro };
            b.Click += alPulsar;
            return b;
        }

        public static Label Etiqueta(string texto, bool negrita = false) => new Label
        {
            Text = texto,
            AutoSize = true,
            Margin = new Padding(3, 8, 6, 3),
            Font = negrita ? FuenteTitulo : Fuente,
            ForeColor = negrita ? Tinta : TextoSuave
        };

        /// <summary>Texto secundario (notas, leyendas, contadores).</summary>
        public static Label Nota(string texto = "") => new Label
        {
            Text = texto,
            AutoSize = true,
            Margin = new Padding(3, 8, 3, 3),
            Font = FuentePequena,
            ForeColor = TextoSuave
        };

        public static NumericUpDown Numero(decimal minimo, decimal maximo, decimal valor, int decimales = 0, int ancho = 90) => new NumericUpDown
        {
            Minimum = minimo,
            Maximum = maximo,
            Value = valor,
            DecimalPlaces = decimales,
            Increment = decimales > 0 ? 0.5m : 1,
            Width = ancho,
            Font = Fuente,
            ThousandsSeparator = true,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Right
        };

        public static ComboBox Combo(int ancho = 220) => new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = ancho,
            Font = Fuente,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White
        };

        public static TextBox Texto(int ancho = 200, bool multilinea = false) => new TextBox
        {
            Width = ancho,
            Font = multilinea ? FuenteMono : Fuente,
            Multiline = multilinea,
            ReadOnly = multilinea,
            BorderStyle = BorderStyle.FixedSingle,
            ScrollBars = multilinea ? ScrollBars.Vertical : ScrollBars.None,
            BackColor = Color.White,
            ForeColor = Tinta
        };

        /// <summary>Tarjeta blanca con título: sustituye al GroupBox. El contenido se acomoda dentro del cuerpo de la tarjeta.</summary>
        public static Tarjeta Grupo(string titulo, Control contenido, string subtitulo = "")
        {
            var t = new Tarjeta { Titulo = titulo, Subtitulo = subtitulo, Dock = DockStyle.Fill };
            contenido.Dock = DockStyle.Fill;
            t.Cuerpo.Controls.Add(contenido);
            return t;
        }

        /// <summary>Texto de estado con color: verde (disponible), naranja (en ruta), rojo (reparación).</summary>
        public static Color ColorDeEstado(string estado) => estado switch
        {
            "Disponible" => Exito,
            "EnRuta" => Acento,
            "EnReparacion" => Alerta,
            _ => Tinta
        };

        /// <summary>Fila horizontal de controles que se acomodan solos.</summary>
        public static FlowLayoutPanel Fila(params Control[] controles)
        {
            var f = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Dock = DockStyle.Top,
                Padding = new Padding(0, 2, 0, 4),
                BackColor = Color.Transparent
            };
            f.Controls.AddRange(controles);
            return f;
        }

        /// <summary>Barra de herramientas: una tarjeta delgada con la fila de controles y un espacio debajo (para acomodarla arriba de la vista).</summary>
        public static Panel Barra(Control fila, int alto = 56)
        {
            var t = new Tarjeta { Compacta = true, Dock = DockStyle.Fill };
            fila.Dock = DockStyle.Fill;
            if (fila is FlowLayoutPanel f) f.Padding = new Padding(0, 3, 0, 0);
            t.Cuerpo.Controls.Add(fila);
            var contenedor = new Panel { Dock = DockStyle.Top, Height = alto + 12, BackColor = Fondo, Padding = new Padding(0, 0, 0, 12) };
            contenedor.Controls.Add(t);
            return contenedor;
        }

        /// <summary>Formulario de captura en dos columnas (etiqueta | control).</summary>
        public static TableLayoutPanel Formulario(params (string etiqueta, Control control)[] campos)
        {
            var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, BackColor = Color.Transparent };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var (etiqueta, control) in campos)
            {
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.Controls.Add(Etiqueta(etiqueta));
                control.Margin = new Padding(3, 4, 3, 4);
                t.Controls.Add(control);
            }
            return t;
        }

        /// <summary>Divide el espacio en dos paneles; la barra divisoria es del color del fondo, así se ve como el espacio entre tarjetas.</summary>
        public static SplitContainer Dividir(Control primero, Control segundo, Orientation orientacion, int distancia)
        {
            var s = new SplitContainer { Dock = DockStyle.Fill, Orientation = orientacion, SplitterWidth = 12, BackColor = Fondo };
            s.Panel1.BackColor = Fondo;
            s.Panel2.BackColor = Fondo;
            s.Panel1.Controls.Add(primero);
            s.Panel2.Controls.Add(segundo);
            primero.Dock = DockStyle.Fill;
            segundo.Dock = DockStyle.Fill;
            bool ajustado = false;
            s.Layout += (_, __) =>
            {
                // Se ajusta una sola vez, cuando el contenedor ya tiene su tamaño real
                int total = orientacion == Orientation.Vertical ? s.Width : s.Height;
                if (ajustado || total < distancia + 60) return;
                ajustado = true;
                s.SplitterDistance = distancia;
            };
            return s;
        }

        // ================================ tablas ================================

        public static DataGridView Tabla(params string[] columnas) => TablaConfigurable(false, columnas);

        /// <summary>Tabla con selección múltiple (Ctrl / Mayús) opcional, filas altas, encabezado claro, insignias de estado y números a la derecha.</summary>
        public static DataGridView TablaConfigurable(bool seleccionMultiple, params string[] columnas)
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = seleccionMultiple,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 38,
                Font = Fuente,
                EnableHeadersVisualStyles = false,
                ShowCellToolTips = true
            };
            g.RowTemplate.Height = 36;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            g.ColumnHeadersDefaultCellStyle.ForeColor = TextoSuave;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 8.5f);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(248, 250, 252);
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextoSuave;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 10, 0);
            g.DefaultCellStyle.BackColor = Color.White;
            g.DefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            g.DefaultCellStyle.SelectionBackColor = PrimarioSuave;
            g.DefaultCellStyle.SelectionForeColor = Tinta;
            g.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            foreach (var c in columnas)
            {
                int indice = g.Columns.Add(c.Replace(" ", ""), c);
                var col = g.Columns[indice];
                col.MinimumWidth = 64;
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                switch (c)
                {
                    case "Guía": col.MinimumWidth = 96; col.FillWeight = 120; break;
                    case "Cliente": case "Descripción": case "Vehículo": case "Ubicación": col.MinimumWidth = 76; col.FillWeight = 150; break;
                    case "Origen": case "Destino": case "Peso kg": col.MinimumWidth = 58; col.FillWeight = 70; break;
                    case "Volumen cm³": col.MinimumWidth = 76; col.FillWeight = 90; break;
                    case "#": col.MinimumWidth = 44; col.FillWeight = 40; break;
                    case "Estado": case "Servicio": case "Envíos": col.MinimumWidth = 90; col.FillWeight = 105; break;
                    case "Posición": case "Lugar": col.MinimumWidth = 130; col.FillWeight = 190; break;
                    case "Progreso": case "Acción": col.MinimumWidth = 110; col.FillWeight = 140; break;
                    case "Ocupación": col.MinimumWidth = 120; col.FillWeight = 120; break;
                }
            }
            g.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.CellFormatting += AlinearNumeros;
            g.CellPainting += PintarCelda;
            g.CellMouseEnter += (_, e) => { if (e.RowIndex >= 0 && !g.Rows[e.RowIndex].Selected) g.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252); };
            g.CellMouseLeave += (_, e) => { if (e.RowIndex >= 0 && e.RowIndex < g.Rows.Count) g.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.Empty; };
            g.Paint += PintarVacio;
            g.Tag = "No hay registros para mostrar.";
            return g;
        }

        /// <summary>Mensaje que se muestra en el centro de la tabla cuando no tiene filas.</summary>
        public static DataGridView ConMensajeVacio(this DataGridView g, string mensaje)
        {
            g.Tag = mensaje;
            return g;
        }

        private static void PintarVacio(object? sender, PaintEventArgs e)
        {
            if (sender is not DataGridView g || g.Rows.Count > 0 || !(g.Tag is string mensaje)) return;
            var area = new Rectangle(0, g.ColumnHeadersHeight, g.Width, Math.Max(0, g.Height - g.ColumnHeadersHeight));
            if (area.Height < 28) return;
            bool conIcono = area.Height >= 110;
            if (conIcono)
                Iconos.Dibujar(e.Graphics, Icono.Info, new RectangleF(area.X + area.Width / 2f - 14, area.Y + area.Height / 2f - 40, 28, 28), TextoTenue, 1.5f);
            int y = conIcono ? area.Y + area.Height / 2 - 6 : area.Y + Math.Max(4, (area.Height - 18) / 2);
            TextRenderer.DrawText(e.Graphics, mensaje, FuentePequena, new Rectangle(area.X + 20, y, area.Width - 40, 34),
                                  TextoSuave, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak);
        }

        // Un valor es "numérico" si es un número, con o sin separadores, y a lo más una unidad (km, ms, kg, %, B, KB...)
        private static readonly Regex PatronNumero = new Regex(
            @"^[\s\-+≈]*\d[\d.,]*\s*(%|km|ms|kg|min|cm³|cm3|B|KB|MB|GB|x|×)?\s*$|^\s*∞\s*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>Regla de la interfaz: los números se alinean a la derecha (columna y encabezado) para poder compararlos de un vistazo.</summary>
        public static bool EsNumerico(object? valor)
        {
            if (valor == null) return false;
            if (valor is int || valor is long || valor is double || valor is decimal || valor is float) return true;
            string t = valor.ToString() ?? "";
            return t.Length > 0 && PatronNumero.IsMatch(t);
        }

        private static void AlinearNumeros(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || sender is not DataGridView g) return;
            if (!EsNumerico(e.Value)) return;
            e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            g.Columns[e.ColumnIndex].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        /// <summary>Colores y texto de la insignia (chip) para los valores de estado conocidos.</summary>
        public static bool Insignia(string valor, out Color fondo, out Color texto, out string etiqueta)
        {
            switch (valor)
            {
                case "Express": fondo = AcentoSuave; texto = Color.FromArgb(194, 65, 12); etiqueta = "Express"; return true;
                case "Estandar": fondo = Neutro; texto = Color.FromArgb(71, 85, 105); etiqueta = "Estándar"; return true;
                case "Recibido": fondo = Neutro; texto = Color.FromArgb(71, 85, 105); etiqueta = "Recibido"; return true;
                case "EnAlmacen": fondo = PrimarioSuave; texto = Color.FromArgb(29, 78, 216); etiqueta = "En almacén"; return true;
                case "Asignado": fondo = Color.FromArgb(237, 233, 254); texto = Color.FromArgb(91, 33, 182); etiqueta = "Asignado"; return true;
                case "EnRuta": fondo = AcentoSuave; texto = Color.FromArgb(194, 65, 12); etiqueta = "En ruta"; return true;
                case "Entregado": fondo = ExitoSuave; texto = Color.FromArgb(21, 128, 61); etiqueta = "Entregado"; return true;
                case "Cancelado": fondo = AlertaSuave; texto = Color.FromArgb(185, 28, 28); etiqueta = "Cancelado"; return true;
                case "Disponible": fondo = ExitoSuave; texto = Color.FromArgb(21, 128, 61); etiqueta = "Disponible"; return true;
                case "EnReparacion": fondo = AlertaSuave; texto = Color.FromArgb(185, 28, 28); etiqueta = "En reparación"; return true;
                case "Acepta": fondo = ExitoSuave; texto = Color.FromArgb(21, 128, 61); etiqueta = "Acepta envíos"; return true;
                case "No acepta": fondo = Neutro; texto = Color.FromArgb(71, 85, 105); etiqueta = "No acepta"; return true;
                case "Aquí": fondo = PrimarioSuave; texto = Color.FromArgb(29, 78, 216); etiqueta = "Aquí"; return true;
                case "Recorrido": fondo = ExitoSuave; texto = Color.FromArgb(21, 128, 61); etiqueta = "Recorrido"; return true;
                case "Pendiente": fondo = Neutro; texto = Color.FromArgb(71, 85, 105); etiqueta = "Pendiente"; return true;
                case "sí": fondo = AvisoSuave; texto = Color.FromArgb(180, 83, 9); etiqueta = "Especial"; return true;
            }
            fondo = texto = Color.Empty;
            etiqueta = valor;
            return false;
        }

        /// <summary>Dibuja una insignia redondeada (chip) dentro del rectángulo dado, alineada a la izquierda.</summary>
        public static void DibujarInsignia(Graphics g, string texto, Rectangle celda, Color fondo, Color colorTexto)
        {
            var tam = TextRenderer.MeasureText(g, texto, FuentePequena, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            int ancho = tam.Width + 20, alto = 22;
            var r = new RectangleF(celda.X + 10, celda.Y + (celda.Height - alto) / 2f, ancho, alto);
            var modo = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ruta = RectanguloRedondeado(r, 11))
            using (var pincel = new SolidBrush(fondo))
                g.FillPath(pincel, ruta);
            g.SmoothingMode = modo;
            TextRenderer.DrawText(g, texto, FuentePequena, Rectangle.Round(r), colorTexto,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void PintarCelda(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (sender is not DataGridView g || e.ColumnIndex < 0) return;

            if (e.RowIndex < 0) // encabezado: línea inferior fina
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.ContentForeground);
                using (var lapiz = new Pen(Borde))
                    e.Graphics!.DrawLine(lapiz, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
                e.Handled = true;
                return;
            }

            string columna = g.Columns[e.ColumnIndex].Name;
            string valor = e.Value?.ToString() ?? "";

            if ((columna == "Servicio" || columna == "Estado" || columna == "Especial" || columna == "Envíos") && Insignia(valor, out var fondo, out var texto, out var etiqueta))
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
                DibujarInsignia(e.Graphics!, etiqueta, e.CellBounds, fondo, texto);
                e.Handled = true;
            }
            else if (columna == "Ocupación" && valor.EndsWith("%") && double.TryParse(valor.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out double pct))
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
                var pista = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y + e.CellBounds.Height / 2 - 4, e.CellBounds.Width - 70, 8);
                if (pista.Width > 20)
                {
                    var color = pct >= 90 ? Alerta : pct >= 60 ? Aviso : pct <= 0 ? TextoTenue : Primario;
                    var modo = e.Graphics!.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var ruta = RectanguloRedondeado(pista, 4)) using (var p = new SolidBrush(Neutro)) e.Graphics.FillPath(p, ruta);
                    int relleno = (int)Math.Round(pista.Width * Math.Min(100, Math.Max(0, pct)) / 100.0);
                    if (relleno > 3)
                        using (var ruta = RectanguloRedondeado(new Rectangle(pista.X, pista.Y, relleno, pista.Height), 4)) using (var p = new SolidBrush(color)) e.Graphics.FillPath(p, ruta);
                    e.Graphics.SmoothingMode = modo;
                    TextRenderer.DrawText(e.Graphics, valor, FuentePequena, new Rectangle(pista.Right + 6, e.CellBounds.Y, 52, e.CellBounds.Height), TextoSuave,
                                          TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                e.Handled = true;
            }
        }
    }
}
