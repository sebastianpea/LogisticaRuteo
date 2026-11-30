using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;
using Logistica.Algoritmos;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Pestaña "Red y rutas": dibuja el grafo ponderado de la red logística, calcula la ruta óptima con Dijkstra,
    /// muestra la traza paso a paso y resalta el camino en el mapa.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcRutas : UserControl, IVistaModulo
    {
        private readonly SistemaLogistico _sistema;
        private readonly PanelDobleBuffer _lienzo = new PanelDobleBuffer();
        private readonly ComboBox _cmbOrigen = Ui.Combo(250);
        private readonly ComboBox _cmbDestino = Ui.Combo(250);
        private readonly Label _lblRed = Ui.Etiqueta("");
        private readonly DataGridView _tablaTraza = Ui.Tabla("Paso", "Vértice fijado", "Distancia (km)", "Relajaciones (vecino: antes → después)");
        private readonly TextBox _txtHoja = Ui.Texto(300, multilinea: true);

        private HojaDeRuta? _rutaActual;
        private ResultadoDijkstra? _dijkstraActual;

        public UcRutas(SistemaLogistico sistema)
        {
            _sistema = sistema;
            Dock = DockStyle.Fill;
            Padding = new Padding(8);

            foreach (var n in _sistema.Ruteo.Nodos())
            {
                _cmbOrigen.Items.Add(n);
                _cmbDestino.Items.Add(n);
            }
            _cmbOrigen.SelectedIndex = 0;
            _cmbDestino.SelectedIndex = Math.Min(9, _cmbDestino.Items.Count - 1);

            _lienzo.Paint += DibujarRed;

            var controles = new Panel { Dock = DockStyle.Fill };
            _tablaTraza.Columns[3].FillWeight = 260;
            var divisionDerecha = Ui.Dividir(Ui.Grupo("Traza de Dijkstra (cola de prioridad con montículo)", _tablaTraza),
                                             Ui.Grupo("Hoja de ruta (reconstrucción recursiva del camino)", _txtHoja),
                                             Orientation.Horizontal, 300);
            controles.Controls.Add(divisionDerecha);
            controles.Controls.Add(Ui.Fila(
                Ui.Boton("Calcular ruta óptima", (_, __) => Ui.Ejecutar(this, Calcular), principal: true),
                Ui.Boton("Cerrar tramo directo", (_, __) => Ui.Ejecutar(this, CerrarTramo)),
                Ui.Boton("Ver matriz de adyacencia", (_, __) => Ui.Ejecutar(this, MostrarMatriz)),
                // TODO Ejercicio 4 (cuando termines el 1 y el 2): agrega aquí un botón "Análisis de la red" que llame a
                //   un método AnalizarRed() tuyo. Ese método debe mostrar con MessageBox.Show(this, texto, "Análisis de la red"):
                //   - cuántas componentes conexas tiene la red  → _sistema.Ruteo.Grafo.ContarComponentesConexas()
                //   - cuál es el domicilio más lejano del origen elegido y a cuántos km está
                //       → _sistema.Ruteo.DomicilioMasLejano(origen.Id) y _sistema.Ruteo.CalcularRuta(...).DistanciaTotalKm
                //   Usa los demás botones de esta fila como modelo.
                _lblRed));
            controles.Controls.Add(Ui.Formulario(("Origen", _cmbOrigen), ("Destino", _cmbDestino)));

            Controls.Add(Ui.Dividir(Ui.Grupo("Red de distribución (grafo ponderado no dirigido, km)", _lienzo),
                                    controles, Orientation.Vertical, 640));
        }

        private void Calcular()
        {
            var origen = (NodoDistribucion)_cmbOrigen.SelectedItem!;
            var destino = (NodoDistribucion)_cmbDestino.SelectedItem!;

            // TODO Ejercicio 3: mide cuánto tarda el cálculo de la ruta.
            //   - Antes de la línea de CalcularRuta crea un cronómetro: var reloj = System.Diagnostics.Stopwatch.StartNew();
            //   - Después de la línea, deténlo con reloj.Stop();
            //   - Al final del método muéstralo, por ejemplo agregándolo a _lblRed.Text:
            //       $"   · Dijkstra: {reloj.Elapsed.TotalMilliseconds:0.000} ms"
            _rutaActual = _sistema.Ruteo.CalcularRuta(origen.Id, destino.Id);
            _dijkstraActual = _sistema.Ruteo.UltimoResultado;
            LlenarTraza();
            _txtHoja.Text = _rutaActual.EsAlcanzable
                ? UcDespacho.FormatearHoja("Ruta simple", _rutaActual)
                : $"No existe camino de {origen.Nombre} a {destino.Nombre}.{Environment.NewLine}" +
                  "El destino está en otra componente del grafo (grafo no conexo): Dijkstra deja su distancia en ∞.";
            _lienzo.Invalidate();
        }

        private void LlenarTraza()
        {
            _tablaTraza.Rows.Clear();
            if (_dijkstraActual == null) return;
            var grafo = _sistema.Ruteo.Grafo;
            foreach (var paso in _dijkstraActual.Traza)
            {
                var sb = new StringBuilder();
                foreach (var r in paso.Relajaciones)
                    sb.Append($"{grafo.ObtenerId(r.Vecino)}: {Km(r.Anterior)} → {Km(r.Nueva)};  ");
                _tablaTraza.Rows.Add(paso.Paso, grafo.ObtenerId(paso.VerticeFijado), paso.DistanciaFijada.ToString("0.0"),
                                     sb.Length == 0 ? "(sin mejoras)" : sb.ToString());
            }
        }

        private static string Km(double d) => double.IsPositiveInfinity(d) ? "∞" : d.ToString("0.0");

        private void CerrarTramo()
        {
            var a = (NodoDistribucion)_cmbOrigen.SelectedItem!;
            var b = (NodoDistribucion)_cmbDestino.SelectedItem!;
            if (!_sistema.Ruteo.CerrarTramo(a.Id, b.Id))
                throw new InvalidOperationException($"No hay un tramo directo entre {a.Id} y {b.Id}.");
            MessageBox.Show(this, $"Se cerró el tramo {a.Id} – {b.Id}. Las siguientes rutas lo evitarán.", "Tramo cerrado");
            Refrescar();
        }

        private void MostrarMatriz()
        {
            var grafo = _sistema.Ruteo.Grafo;
            var m = grafo.ObtenerMatrizAdyacencia();
            int n = grafo.CantidadVertices;
            var tabla = Ui.Tabla();
            tabla.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            tabla.Columns.Add("v", "");
            for (int j = 0; j < n; j++) tabla.Columns.Add("c" + j, grafo.ObtenerId(j));
            for (int i = 0; i < n; i++)
            {
                var fila = new object[n + 1];
                fila[0] = grafo.ObtenerId(i);
                for (int j = 0; j < n; j++) fila[j + 1] = double.IsPositiveInfinity(m[i, j]) ? "∞" : m[i, j].ToString("0.0");
                tabla.Rows.Add(fila);
            }
            using var ventana = new Form { Text = $"Matriz de adyacencia ({n}×{n}) – espacio O(V²)", Width = 1100, Height = 560, StartPosition = FormStartPosition.CenterParent };
            ventana.Controls.Add(tabla);
            ventana.ShowDialog(this);
        }

        public void Refrescar()
        {
            var g = _sistema.Ruteo.Grafo;
            _lblRed.Text = $"   V = {g.CantidadVertices}, E = {g.CantidadAristas} · ¿Conexo? {(g.EsConexo() ? "sí" : "no (hay domicilios sin acceso)")}";
            _lienzo.Invalidate();
        }

        // ============================== DIBUJO DEL GRAFO ==============================

        private void DibujarRed(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var grafo = _sistema.Ruteo.Grafo;
            int margen = 34;
            float escalaX = (_lienzo.Width - 2 * margen) / 1000f;
            float escalaY = (_lienzo.Height - 2 * margen) / 1000f;
            PointF Pos(NodoDistribucion n) => new PointF(margen + (float)n.X * escalaX, margen + (float)n.Y * escalaY);

            using var fuente = new Font("Segoe UI", 7.5f);
            using var fuenteId = new Font("Segoe UI Semibold", 8f);
            using var lapizArista = new Pen(Color.FromArgb(203, 213, 225), 1.6f);
            using var lapizRuta = new Pen(Ui.Acento, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var pincelDistancia = new SolidBrush(Ui.Acento);

            // Aristas (cada una una vez: solo de i a j con i < j)
            for (int i = 0; i < grafo.CantidadVertices; i++)
                foreach (var a in grafo.Vecinos(i))
                {
                    if (a.Destino < i) continue;
                    var p1 = Pos(grafo.ObtenerDato(i));
                    var p2 = Pos(grafo.ObtenerDato(a.Destino));
                    g.DrawLine(lapizArista, p1, p2);
                    g.DrawString(a.Peso.ToString("0.0"), fuente, Brushes.SlateGray, (p1.X + p2.X) / 2 + 2, (p1.Y + p2.Y) / 2 - 12);
                }

            // Ruta resaltada
            if (_rutaActual != null)
                foreach (var t in _rutaActual.Tramos) g.DrawLine(lapizRuta, Pos(t.Desde), Pos(t.Hasta));

            // Vértices
            for (int i = 0; i < grafo.CantidadVertices; i++)
            {
                var n = grafo.ObtenerDato(i);
                var p = Pos(n);
                float r = n.Tipo == TipoNodo.Domicilio ? 13 : 17;
                Color relleno = n.Tipo switch
                {
                    TipoNodo.AlmacenCentral => Ui.Primario,
                    TipoNodo.CentroAcopio => Color.FromArgb(37, 99, 235),
                    _ => grafo.Grado(i) == 0 ? Color.FromArgb(226, 232, 240) : Color.White
                };
                using var pincel = new SolidBrush(relleno);
                using var borde = new Pen(n.Tipo == TipoNodo.Domicilio ? Ui.Primario : Color.White, 2);
                g.FillEllipse(pincel, p.X - r, p.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(borde, p.X - r, p.Y - r, 2 * r, 2 * r);
                var colorTexto = n.Tipo == TipoNodo.Domicilio ? Brushes.Black : Brushes.White;
                var tam = g.MeasureString(n.Id, fuenteId);
                g.DrawString(n.Id, fuenteId, colorTexto, p.X - tam.Width / 2, p.Y - tam.Height / 2);
                g.DrawString(n.Nombre, fuente, Brushes.DimGray, p.X - 30, p.Y + r + 1);

                if (_dijkstraActual != null) // distancia mínima desde el origen
                {
                    string d = "d=" + Km(_dijkstraActual.Distancias[i]);
                    g.DrawString(d, fuente, pincelDistancia, p.X + r - 2, p.Y - r - 10);
                }
            }

            g.DrawString("■ Almacén   ■ Centro de acopio   ○ Domicilio   ━ Ruta óptima", fuente, Brushes.DimGray, 6, _lienzo.Height - 16);
        }
    }
}
