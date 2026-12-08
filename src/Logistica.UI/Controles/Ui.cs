using System;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Logistica.UI
{
    /// <summary>Cada pestaña implementa esta interfaz para volver a pintar sus datos cuando el sistema cambia.</summary>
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

    /// <summary>Fábrica de controles con el estilo común de la aplicación (evita repetir código en cada vista).</summary>
    public static class Ui
    {
        // Paleta: azul marino (barra lateral y encabezados), azul de acción, gris claro de fondo y naranja de resalte.
        public static readonly Color AzulMarino = Color.FromArgb(15, 23, 42);
        public static readonly Color AzulMarinoClaro = Color.FromArgb(30, 41, 59);
        public static readonly Color Primario = Color.FromArgb(30, 64, 175);    // azul de acción (botones, encabezados de tabla)
        public static readonly Color Acento = Color.FromArgb(234, 88, 12);      // naranja (express, ruta)
        public static readonly Color Fondo = Color.FromArgb(241, 245, 249);     // gris claro
        public static readonly Color TextoSuave = Color.FromArgb(71, 85, 105);
        public static readonly Color Exito = Color.FromArgb(22, 163, 74);
        public static readonly Color Alerta = Color.FromArgb(220, 38, 38);
        public static readonly Font Fuente = new Font("Segoe UI", 9.5f);
        public static readonly Font FuenteTitulo = new Font("Segoe UI Semibold", 11f);
        public static readonly Font FuenteMono = new Font("Consolas", 9.5f);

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
                MessageBox.Show(dueño.FindForm(), ex.Message, "No se pudo completar la operación",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static Button Boton(string texto, EventHandler alPulsar, bool principal = false)
        {
            var b = new Button
            {
                Text = texto,
                AutoSize = true,
                Padding = new Padding(8, 3, 8, 3),
                Margin = new Padding(3),
                FlatStyle = FlatStyle.Flat,
                Font = Fuente,
                BackColor = principal ? Primario : Color.White,
                ForeColor = principal ? Color.White : Primario,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Primario;
            b.Click += alPulsar;
            return b;
        }

        public static Label Etiqueta(string texto, bool negrita = false) => new Label
        {
            Text = texto,
            AutoSize = true,
            Margin = new Padding(3, 7, 3, 3),
            Font = negrita ? FuenteTitulo : Fuente,
            ForeColor = negrita ? Primario : Color.Black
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
            ThousandsSeparator = true
        };

        public static ComboBox Combo(int ancho = 220) => new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = ancho,
            Font = Fuente
        };

        public static TextBox Texto(int ancho = 200, bool multilinea = false) => new TextBox
        {
            Width = ancho,
            Font = multilinea ? FuenteMono : Fuente,
            Multiline = multilinea,
            ReadOnly = multilinea,
            ScrollBars = multilinea ? ScrollBars.Vertical : ScrollBars.None,
            BackColor = multilinea ? Color.White : SystemColors.Window
        };

        public static DataGridView Tabla(params string[] columnas) => TablaConfigurable(false, columnas);

        /// <summary>Tabla con selección múltiple (Ctrl / Mayús) opcional. Los números siempre quedan alineados a la derecha.</summary>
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
                Font = Fuente,
                EnableHeadersVisualStyles = false
            };
            g.ColumnHeadersDefaultCellStyle.BackColor = Primario;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5f);
            g.AlternatingRowsDefaultCellStyle.BackColor = Fondo;
            foreach (var c in columnas) g.Columns.Add(c.Replace(" ", ""), c);
            g.CellFormatting += AlinearNumeros;
            return g;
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

        public static GroupBox Grupo(string titulo, Control contenido)
        {
            var grupo = new GroupBox
            {
                Text = titulo,
                Dock = DockStyle.Fill,
                Font = FuenteTitulo,
                ForeColor = Primario,
                Padding = new Padding(8)
            };
            contenido.Dock = DockStyle.Fill;
            contenido.Font = Fuente;
            contenido.ForeColor = Color.Black;
            grupo.Controls.Add(contenido);
            return grupo;
        }

        /// <summary>Texto de estado con color: verde (disponible), naranja (en ruta), rojo (reparación).</summary>
        public static Color ColorDeEstado(string estado) => estado switch
        {
            "Disponible" => Exito,
            "EnRuta" => Acento,
            "EnReparacion" => Alerta,
            _ => Color.Black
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
                Padding = new Padding(0, 2, 0, 2)
            };
            f.Controls.AddRange(controles);
            return f;
        }

        /// <summary>Formulario de captura en dos columnas (etiqueta | control).</summary>
        public static TableLayoutPanel Formulario(params (string etiqueta, Control control)[] campos)
        {
            var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var (etiqueta, control) in campos)
            {
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.Controls.Add(Etiqueta(etiqueta));
                control.Margin = new Padding(3);
                t.Controls.Add(control);
            }
            return t;
        }

        /// <summary>Divide el espacio en dos paneles con una barra movible.</summary>
        public static SplitContainer Dividir(Control primero, Control segundo, Orientation orientacion, int distancia)
        {
            var s = new SplitContainer { Dock = DockStyle.Fill, Orientation = orientacion, SplitterWidth = 6 };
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
    }
}
