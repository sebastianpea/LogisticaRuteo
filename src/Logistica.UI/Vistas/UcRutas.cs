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
    /// Módulo "Red y rutas": grafo ponderado EDITABLE (alta y baja de vértices y tramos con peso, unir vértices aislados o cualquiera,
    /// reubicar), detección de islas, Dijkstra paso a paso y el estado Fijado / No fijado de cada vértice.
    /// Clic sobre un vértice del mapa: lo asigna alternadamente como origen y destino.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcRutas : UserControl, IVistaModulo
    {
        private const int MargenMapa = 34;
        private const float RadioClic = 22f;
        private const double UnidadesMapa = 1000.0;
        private const double KmPorUnidadPorOmision = 0.02;

        private readonly SistemaLogistico _sistema;
        private readonly Action _alCambiar;
        private readonly PanelDobleBuffer _lienzo = new PanelDobleBuffer();
        private readonly ComboBox _cmbOrigen = Ui.Combo(260);
        private readonly ComboBox _cmbDestino = Ui.Combo(260);
        private readonly Label _lblRed = Ui.Etiqueta("");
        private readonly Label _lblIslas = Ui.Etiqueta("");
        private readonly DataGridView _tablaTraza = Ui.Tabla("Paso", "Vértice fijado", "Distancia (km)", "Relajaciones (vecino: antes → después)");
        private readonly DataGridView _tablaEstado = Ui.Tabla("Vértice", "Nombre", "Distancia (km)", "Estado");
        private readonly TextBox _txtHoja = Ui.Texto(300, multilinea: true);

        // Edición del grafo
        private readonly TextBox _txtId = Ui.Texto(90);
        private readonly TextBox _txtNombre = Ui.Texto(190);
        private readonly ComboBox _cmbTipo = Ui.Combo(150);
        private readonly TextBox _txtCp = Ui.Texto(80);
        private readonly NumericUpDown _numX = Ui.Numero(0, 1000, 500, 0, 80);
        private readonly NumericUpDown _numY = Ui.Numero(0, 1000, 500, 0, 80);
        private readonly CheckBox _chkColocar = new CheckBox { Text = "Clic en el mapa fija X, Y del nuevo vértice", AutoSize = true, Margin = new Padding(8, 7, 3, 3) };
        private readonly NumericUpDown _numKm = Ui.Numero(0.1m, (decimal)ConfiguracionSistema.Actual.DistanciaMaximaTramoKm, 5, 1, 90);

        private HojaDeRuta? _rutaActual;
        private ResultadoDijkstra? _dijkstraActual;
        private bool _siguienteEsOrigen = true;
        private bool _actualizando;

        public UcRutas(SistemaLogistico sistema, Action alCambiar)
        {
            _sistema = sistema;
            _alCambiar = alCambiar;
            Dock = DockStyle.Fill;

            _cmbTipo.Items.AddRange(new object[] { TipoNodo.Domicilio, TipoNodo.CentroAcopio, TipoNodo.AlmacenCentral });
            _cmbTipo.SelectedIndex = 0;
            LlenarCombos();

            _lienzo.Paint += DibujarRed;
            _lienzo.MouseClick += AlHacerClicEnMapa;

            // Pestaña 1: ruta óptima (origen, destino, botones y hoja de ruta)
            var rutas = new Panel { Dock = DockStyle.Fill };
            _txtHoja.Dock = DockStyle.Fill;
            rutas.Controls.Add(_txtHoja);
            rutas.Controls.Add(Ui.Fila(
                Ui.Boton("Calcular ruta óptima", (_, __) => Ui.Ejecutar(this, Calcular), principal: true),
                Ui.Boton("Matriz de adyacencia", (_, __) => Ui.Ejecutar(this, MostrarMatriz)),
                Ui.Boton("Análisis de la red", (_, __) => Ui.Ejecutar(this, AnalizarRed))));
            rutas.Controls.Add(Ui.Formulario(("Origen", _cmbOrigen), ("Destino", _cmbDestino)));

            // Pestaña 2: traza paso a paso del algoritmo de Dijkstra
            _tablaTraza.Columns[3].FillWeight = 260;
            var tablas = Ui.Dividir(Ui.Grupo("Traza de Dijkstra (cola de prioridad con montículo)", _tablaTraza),
                                    Ui.Grupo("Estado de cada vértice: los NO fijados (sin camino) aparecen primero", _tablaEstado),
                                    Orientation.Horizontal, 250);

            // Pestaña 3: edición del grafo
            var edicion = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            edicion.Controls.Add(Ui.Fila(
                Ui.Boton("Unir islas automáticamente", (_, __) => Ui.Ejecutar(this, UnirIslas), principal: true),
                _lblIslas));
            edicion.Controls.Add(Ui.Fila(
                Ui.Etiqueta("Peso del tramo (km):"), _numKm,
                Ui.Boton("Unir origen ↔ destino", (_, __) => Ui.Ejecutar(this, UnirSeleccionados), principal: true),
                Ui.Boton("Cambiar peso", (_, __) => Ui.Ejecutar(this, CambiarPeso)),
                Ui.Boton("Quitar tramo", (_, __) => Ui.Ejecutar(this, QuitarTramo)),
                Ui.Boton("Cerrar tramo (ruta)", (_, __) => Ui.Ejecutar(this, CerrarTramo))));
            edicion.Controls.Add(Ui.Fila(
                Ui.Boton("Agregar vértice", (_, __) => Ui.Ejecutar(this, AgregarVertice), principal: true),
                Ui.Boton("Eliminar el vértice «origen»", (_, __) => Ui.Ejecutar(this, EliminarVertice)), _chkColocar));
            edicion.Controls.Add(Ui.Formulario(
                ("Id (ej. D-40)", _txtId), ("Nombre", _txtNombre), ("Tipo", _cmbTipo), ("Código postal", _txtCp), ("X (0-1000)", _numX), ("Y (0-1000)", _numY)));

            var pestanas = new Pestanas { Dock = DockStyle.Fill };
            pestanas.Agregar("Ruta óptima", Ui.Grupo("Ruta más corta (Dijkstra) y hoja de ruta", rutas, "Elige origen y destino, o haz clic en los vértices del mapa"));
            pestanas.Agregar("Traza de Dijkstra", tablas);
            pestanas.Agregar("Editar la red", Ui.Grupo("Editar el grafo", edicion, "Alta y baja de vértices y tramos con peso"));

            Controls.Add(Ui.Dividir(Ui.Grupo("Red de distribución", _lienzo, "Clic en un vértice = origen / destino"), pestanas, Orientation.Vertical, 660));
            Controls.Add(Ui.Barra(Ui.Fila(_lblRed), 44));
        }

        private void LlenarCombos()
        {
            _actualizando = true;
            string? o = (_cmbOrigen.SelectedItem as NodoDistribucion)?.Id;
            string? d = (_cmbDestino.SelectedItem as NodoDistribucion)?.Id;
            _cmbOrigen.Items.Clear();
            _cmbDestino.Items.Clear();
            foreach (var n in _sistema.Ruteo.Nodos()) { _cmbOrigen.Items.Add(n); _cmbDestino.Items.Add(n); }
            Seleccionar(_cmbOrigen, o, 0);
            Seleccionar(_cmbDestino, d, Math.Min(9, _cmbDestino.Items.Count - 1));
            _actualizando = false;
        }

        private static void Seleccionar(ComboBox combo, string? id, int porOmision)
        {
            for (int i = 0; i < combo.Items.Count; i++)
                if (combo.Items[i] is NodoDistribucion n && n.Id == id) { combo.SelectedIndex = i; return; }
            if (combo.Items.Count > 0) combo.SelectedIndex = Math.Max(0, Math.Min(porOmision, combo.Items.Count - 1));
        }

        private NodoDistribucion Origen => (NodoDistribucion)(_cmbOrigen.SelectedItem ?? throw new InvalidOperationException("Selecciona un vértice de origen."));
        private NodoDistribucion Destino => (NodoDistribucion)(_cmbDestino.SelectedItem ?? throw new InvalidOperationException("Selecciona un vértice de destino."));

        // ============================== EDICIÓN ==============================

        private void AgregarVertice()
        {
            string id = _txtId.Text.Trim().ToUpperInvariant();
            if (id.Length == 0) throw new ArgumentException("Escribe el id del nuevo vértice (por ejemplo D-40).");
            string nombre = _txtNombre.Text.Trim().Length == 0 ? "Punto " + id : _txtNombre.Text.Trim();
            string cp = _txtCp.Text.Trim().Length == 0 ? "25000" : _txtCp.Text.Trim();
            var nodo = new NodoDistribucion(id, nombre, (TipoNodo)_cmbTipo.SelectedItem!, cp, (double)_numX.Value, (double)_numY.Value);
            _sistema.AgregarNodo(nodo);
            _txtId.Clear();
            _txtNombre.Clear();
            MessageBox.Show(this, $"Vértice {id} agregado. Queda AISLADO (grado 0) hasta que lo unas con un tramo o uses «Unir islas».", "Vértice agregado");
            _alCambiar();
        }

        private void EliminarVertice()
        {
            var n = Origen;
            var r = MessageBox.Show(this, $"¿Eliminar el vértice {n.Id} y todos sus tramos?", "Confirmar baja", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
            _sistema.EliminarNodo(n.Id);
            _rutaActual = null;
            _dijkstraActual = null;
            _alCambiar();
        }

        private void UnirSeleccionados()
        {
            var a = Origen;
            var b = Destino;
            if (a.Id == b.Id) throw new ArgumentException("Elige dos vértices distintos.");
            _sistema.AgregarTramo(a.Id, b.Id, (double)_numKm.Value);
            _alCambiar();
        }

        private void CambiarPeso()
        {
            _sistema.ActualizarTramo(Origen.Id, Destino.Id, (double)_numKm.Value);
            _alCambiar();
        }

        private void QuitarTramo()
        {
            var a = Origen;
            var b = Destino;
            if (!_sistema.EliminarTramo(a.Id, b.Id)) throw new InvalidOperationException($"No hay un tramo directo entre {a.Id} y {b.Id}.");
            _alCambiar();
        }

        private void CerrarTramo()
        {
            var a = Origen;
            var b = Destino;
            if (!_sistema.Ruteo.CerrarTramo(a.Id, b.Id))
                throw new InvalidOperationException($"No hay un tramo directo entre {a.Id} y {b.Id}.");
            MessageBox.Show(this, $"Se cerró el tramo {a.Id} – {b.Id}. Las siguientes rutas lo evitarán.", "Tramo cerrado");
            _alCambiar();
        }

        /// <summary>Km por unidad del mapa, calculado con los tramos existentes (para dar un peso razonable a tramos nuevos).</summary>
        private double KmPorUnidad()
        {
            var grafo = _sistema.Ruteo.Grafo;
            double suma = 0;
            int cuenta = 0;
            for (int i = 0; i < grafo.CantidadVertices; i++)
                foreach (var a in grafo.Vecinos(i))
                {
                    if (a.Destino < i) continue;
                    double d = Distancia(grafo.ObtenerDato(i), grafo.ObtenerDato(a.Destino));
                    if (d <= 0) continue;
                    suma += a.Peso / d;
                    cuenta++;
                }
            return cuenta == 0 ? KmPorUnidadPorOmision : suma / cuenta;
        }

        private static double Distancia(NodoDistribucion a, NodoDistribucion b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Une cada isla con la red principal: para cada isla secundaria busca el par de vértices más cercano
        /// (por coordenadas) hacia cualquier vértice ya conectado a la isla principal y crea un tramo con ese peso estimado.
        /// </summary>
        private void UnirIslas()
        {
            var ruteo = _sistema.Ruteo;
            int unidas = 0;
            var detalle = new StringBuilder();
            double factor = KmPorUnidad();
            double maximo = ConfiguracionSistema.Actual.DistanciaMaximaTramoKm;

            while (ruteo.ContarIslas() > 1)
            {
                var islas = ruteo.Islas();
                var principal = islas[0];
                for (int i = 1; i < islas.Cantidad; i++) if (islas[i].Cantidad > principal.Cantidad) principal = islas[i];

                NodoDistribucion? mejorA = null, mejorB = null;
                double mejor = double.PositiveInfinity;
                for (int i = 0; i < islas.Cantidad; i++)
                {
                    if (ReferenceEquals(islas[i], principal)) continue;
                    foreach (var a in islas[i])
                        foreach (var b in principal)
                        {
                            double d = Distancia(a, b);
                            if (d < mejor) { mejor = d; mejorA = a; mejorB = b; }
                        }
                    break; // una isla secundaria por iteración; el ciclo recalcula las islas
                }
                if (mejorA == null || mejorB == null) break;
                double km = Math.Round(Math.Min(maximo, Math.Max(0.1, mejor * factor)), 1);
                _sistema.AgregarTramo(mejorA.Id, mejorB.Id, km);
                detalle.AppendLine($"  {mejorA.Id} ↔ {mejorB.Id}: {km:0.0} km");
                unidas++;
            }

            MessageBox.Show(this, unidas == 0 ? "La red ya es una sola isla: no hay nada que unir."
                                              : $"Se crearon {unidas} tramo(s) para unir las islas:{Environment.NewLine}{detalle}",
                            "Unir islas");
            _alCambiar();
        }

        private void AnalizarRed()
        {
            var ruteo = _sistema.Ruteo;
            var origen = Origen;
            var lejano = ruteo.DomicilioMasLejano(origen.Id);
            var sb = new StringBuilder();
            sb.AppendLine($"Componentes conexas (islas): {ruteo.ContarIslas()}");
            foreach (var isla in ruteo.Islas())
            {
                sb.Append("  • ").Append(isla.Cantidad).Append(" vértice(s): ");
                int k = 0;
                foreach (var n in isla) { if (k++ >= 8) { sb.Append("…"); break; } sb.Append(n.Id).Append(' '); }
                sb.AppendLine();
            }
            if (lejano == null) sb.AppendLine($"Desde {origen.Id} no hay domicilios alcanzables.");
            else sb.AppendLine($"Domicilio más lejano desde {origen.Id}: {lejano.Nombre} ({lejano.Id}) a {ruteo.CalcularRuta(origen.Id, lejano.Id).DistanciaTotalKm:0.0} km.");
            MessageBox.Show(this, sb.ToString(), "Análisis de la red");
        }

        // ============================== RUTAS ==============================

        private void Calcular()
        {
            var origen = Origen;
            var destino = Destino;
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            _rutaActual = _sistema.Ruteo.CalcularRuta(origen.Id, destino.Id);
            reloj.Stop();
            _dijkstraActual = _sistema.Ruteo.UltimoResultado;
            LlenarTraza();
            LlenarEstadoVertices();
            _txtHoja.Text = (_rutaActual.EsAlcanzable
                ? UcDespacho.FormatearHoja("Ruta simple", _rutaActual)
                : $"No existe camino de {origen.Nombre} a {destino.Nombre}.{Environment.NewLine}" +
                  "El destino está en otra isla (grafo no conexo): Dijkstra deja su distancia en ∞. Usa «Unir islas» para conectarlo.")
                + $"{Environment.NewLine}Dijkstra: {reloj.Elapsed.TotalMilliseconds:0.000} ms";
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
                _tablaTraza.Rows.Add(paso.Paso, grafo.ObtenerId(paso.VerticeFijado), paso.DistanciaFijada.ToString("N1"),
                                     sb.Length == 0 ? "(sin mejoras)" : sb.ToString());
            }
        }

        /// <summary>Un vértice queda «Fijado» cuando Dijkstra ya le encontró distancia definitiva; los «No fijados» (∞) van primero.</summary>
        private void LlenarEstadoVertices()
        {
            _tablaEstado.Rows.Clear();
            if (_dijkstraActual == null) return;
            var grafo = _sistema.Ruteo.Grafo;
            for (int pasada = 0; pasada < 2; pasada++)
                for (int i = 0; i < grafo.CantidadVertices; i++)
                {
                    bool fijado = _dijkstraActual.EsAlcanzable(i);
                    if (fijado != (pasada == 1)) continue;
                    var n = grafo.ObtenerDato(i);
                    int fila = _tablaEstado.Rows.Add(n.Id, n.Nombre, Km(_dijkstraActual.Distancias[i]), fijado ? "Fijado" : "No fijado");
                    if (!fijado) _tablaEstado.Rows[fila].Cells[3].Style.ForeColor = Ui.Alerta;
                }
        }

        private static string Km(double d) => double.IsPositiveInfinity(d) ? "∞" : d.ToString("N1");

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
            LlenarCombos();
            var g = _sistema.Ruteo.Grafo;
            int islas = _sistema.Ruteo.ContarIslas();
            _lblRed.Text = $"   V = {g.CantidadVertices}, E = {g.CantidadAristas} · Islas: {islas} {(islas <= 1 ? "(red conexa)" : "(hay vértices sin acceso: usa «Unir islas»)")}";
            _lblIslas.Text = islas <= 1 ? "   La red es una sola isla." : $"   Hay {islas} islas desconectadas.";
            // Si el grafo cambió, la ruta dibujada puede ya no existir
            _rutaActual = null;
            _dijkstraActual = null;
            _tablaTraza.Rows.Clear();
            _tablaEstado.Rows.Clear();
            _lienzo.Invalidate();
        }

        // ============================== MAPA ==============================

        private PointF Posicion(NodoDistribucion n)
        {
            float escalaX = (_lienzo.Width - 2 * MargenMapa) / (float)UnidadesMapa;
            float escalaY = (_lienzo.Height - 2 * MargenMapa) / (float)UnidadesMapa;
            return new PointF(MargenMapa + (float)n.X * escalaX, MargenMapa + (float)n.Y * escalaY);
        }

        private void AlHacerClicEnMapa(object? sender, MouseEventArgs e)
        {
            if (_chkColocar.Checked)
            {
                float escalaX = (_lienzo.Width - 2 * MargenMapa) / (float)UnidadesMapa;
                float escalaY = (_lienzo.Height - 2 * MargenMapa) / (float)UnidadesMapa;
                _numX.Value = (decimal)Math.Max(0, Math.Min(UnidadesMapa, (e.X - MargenMapa) / escalaX));
                _numY.Value = (decimal)Math.Max(0, Math.Min(UnidadesMapa, (e.Y - MargenMapa) / escalaY));
                _lienzo.Invalidate();
                return;
            }
            var grafo = _sistema.Ruteo.Grafo;
            NodoDistribucion? elegido = null;
            float mejor = RadioClic;
            for (int i = 0; i < grafo.CantidadVertices; i++)
            {
                var n = grafo.ObtenerDato(i);
                var p = Posicion(n);
                float d = (float)Math.Sqrt((p.X - e.X) * (p.X - e.X) + (p.Y - e.Y) * (p.Y - e.Y));
                if (d < mejor) { mejor = d; elegido = n; }
            }
            if (elegido == null) return;
            Seleccionar(_siguienteEsOrigen ? _cmbOrigen : _cmbDestino, elegido.Id, 0);
            _siguienteEsOrigen = !_siguienteEsOrigen;
            _lienzo.Invalidate();
        }

        /// <summary>Marca cada camión en el nodo donde está: naranja = en ruta, azul = recargando, verde = disponible, rojo = reparación.</summary>
        private void DibujarCamiones(Graphics g, GrafoPonderado<NodoDistribucion> grafo)
        {
            // Varios camiones pueden coincidir en un nodo (por ejemplo, en un almacén): se apilan hacia arriba
            var porNodo = new System.Collections.Generic.Dictionary<string, int>();
            using var fuente = new Font("Segoe UI Semibold", 7.5f);
            foreach (var v in _sistema.Flota.Vehiculos)
            {
                string nodoId = v.NodoActualId;
                if (nodoId.Length == 0 || !grafo.ExisteVertice(nodoId)) continue;
                var p = Posicion(grafo.ObtenerDato(grafo.ObtenerIndice(nodoId)));
                porNodo.TryGetValue(nodoId, out int apilados);
                porNodo[nodoId] = apilados + 1;
                Color color = v.Estado == EstadoVehiculo.EnReparacion ? Ui.Alerta
                            : v.EnRecarga ? Ui.Primario
                            : v.Estado == EstadoVehiculo.EnRuta ? Ui.Acento : Ui.Exito;
                var caja = new RectangleF(p.X + 14 + apilados * 0, p.Y - 34 - apilados * 24, 62, 20);
                using (var ruta = Ui.RectanguloRedondeado(caja, 6)) using (var b = new SolidBrush(color)) g.FillPath(b, ruta);
                Iconos.Dibujar(g, Icono.Camion, new RectangleF(caja.X + 3, caja.Y + 2, 16, 16), Color.White, 1.5f);
                string etiqueta = v.Placa.Substring(Math.Max(0, v.Placa.Length - 3));
                TextRenderer.DrawText(g, etiqueta, fuente, new Rectangle((int)caja.X + 20, (int)caja.Y, 42, 20), Color.White,
                                      TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private void DibujarRed(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var grafo = _sistema.Ruteo.Grafo;

            using var fuente = new Font("Segoe UI", 7.5f);
            using var fuenteId = new Font("Segoe UI Semibold", 8f);
            using var lapizArista = new Pen(Color.FromArgb(203, 213, 225), 1.6f);
            using var lapizRuta = new Pen(Ui.Acento, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var pincelDistancia = new SolidBrush(Ui.Acento);

            for (int i = 0; i < grafo.CantidadVertices; i++)
                foreach (var a in grafo.Vecinos(i))
                {
                    if (a.Destino < i) continue;
                    var p1 = Posicion(grafo.ObtenerDato(i));
                    var p2 = Posicion(grafo.ObtenerDato(a.Destino));
                    g.DrawLine(lapizArista, p1, p2);
                    g.DrawString(a.Peso.ToString("0.0"), fuente, Brushes.SlateGray, (p1.X + p2.X) / 2 + 2, (p1.Y + p2.Y) / 2 - 12);
                }

            if (_rutaActual != null)
                foreach (var t in _rutaActual.Tramos) g.DrawLine(lapizRuta, Posicion(t.Desde), Posicion(t.Hasta));

            string? idOrigen = (_cmbOrigen.SelectedItem as NodoDistribucion)?.Id;
            string? idDestino = (_cmbDestino.SelectedItem as NodoDistribucion)?.Id;
            for (int i = 0; i < grafo.CantidadVertices; i++)
            {
                var n = grafo.ObtenerDato(i);
                var p = Posicion(n);
                float r = n.Tipo == TipoNodo.Domicilio ? 13 : 17;
                Color relleno = n.Tipo switch
                {
                    TipoNodo.AlmacenCentral => Ui.AzulMarino,
                    TipoNodo.CentroAcopio => Ui.Primario,
                    _ => grafo.Grado(i) == 0 ? Color.FromArgb(226, 232, 240) : Color.White
                };
                using var pincel = new SolidBrush(relleno);
                bool marcado = n.Id == idOrigen || n.Id == idDestino;
                using var borde = new Pen(marcado ? Ui.Acento : (n.Tipo == TipoNodo.Domicilio ? Ui.Primario : Color.White), marcado ? 3.5f : 2f);
                g.FillEllipse(pincel, p.X - r, p.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(borde, p.X - r, p.Y - r, 2 * r, 2 * r);
                var colorTexto = n.Tipo == TipoNodo.Domicilio ? Brushes.Black : Brushes.White;
                var tam = g.MeasureString(n.Id, fuenteId);
                g.DrawString(n.Id, fuenteId, colorTexto, p.X - tam.Width / 2, p.Y - tam.Height / 2);
                g.DrawString(n.Nombre, fuente, Brushes.DimGray, p.X - 30, p.Y + r + 1);

                if (_dijkstraActual != null && i < _dijkstraActual.Distancias.Length)
                    g.DrawString("d=" + Km(_dijkstraActual.Distancias[i]), fuente, pincelDistancia, p.X + r - 2, p.Y - r - 10);
            }

            DibujarCamiones(g, grafo);

            if (_chkColocar.Checked)
            {
                float escalaX = (_lienzo.Width - 2 * MargenMapa) / (float)UnidadesMapa;
                float escalaY = (_lienzo.Height - 2 * MargenMapa) / (float)UnidadesMapa;
                float x = MargenMapa + (float)_numX.Value * escalaX, y = MargenMapa + (float)_numY.Value * escalaY;
                using var lapiz = new Pen(Ui.Acento, 2f) { DashStyle = DashStyle.Dash };
                g.DrawEllipse(lapiz, x - 11, y - 11, 22, 22);
            }
            g.DrawString("Camión:  naranja = en ruta · azul = recargando · verde = disponible · rojo = taller", fuente, Brushes.DimGray, 6, _lienzo.Height - 30);
            g.DrawString("● Almacén   ● Centro de acopio   ○ Domicilio   ◌ Aislado   ━ Ruta óptima", fuente, Brushes.DimGray, 6, _lienzo.Height - 16);
        }
    }
}
