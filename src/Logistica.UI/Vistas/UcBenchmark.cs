using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Módulo "Banco de pruebas". Se ejecuta POR PARTES (ordenamientos, búsquedas, estructuras; cada tamaño elegible) en un hilo
    /// de fondo. Cada medición aparece en la tabla y en la gráfica apenas termina, con barra de progreso y botón Cancelar;
    /// al terminar se arman las tablas comparativas (tiempo, comparaciones, memoria, tiempo contra espacio y ganadores).
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcBenchmark : UserControl, IVistaModulo
    {
        private readonly DataGridView _tabla = Ui.Tabla("Prueba", "Algoritmo", "Criterio", "N", "Tiempo ms", "CPU ms", "Comparaciones", "Teórico", "Complejidad", "Mem. aux.", "Espacio teórico");
        private readonly GraficaLineas _grafica = new GraficaLineas();
        private readonly ComboBox _cmbVista = Ui.Combo(330);
        private readonly ComboBox _cmbCriterio = Ui.Combo(140);
        private readonly CheckBox _chkLog = new CheckBox { Text = "Escala logarítmica", AutoSize = true, Margin = new Padding(8, 7, 3, 3), Checked = true };

        private readonly CheckBox _chkOrdenar = new CheckBox { Text = "Ordenamientos", AutoSize = true, Checked = true, Margin = new Padding(8, 7, 3, 3) };
        private readonly CheckBox _chkBuscar = new CheckBox { Text = "Búsquedas", AutoSize = true, Checked = true, Margin = new Padding(8, 7, 3, 3) };
        private readonly CheckBox _chkEstructuras = new CheckBox { Text = "Estructuras", AutoSize = true, Checked = true, Margin = new Padding(8, 7, 3, 3) };
        private readonly CheckBox _chkInsercion = new CheckBox { Text = "Incluir Inserción O(n²) (lenta)", AutoSize = true, Checked = true, Margin = new Padding(8, 7, 3, 3) };
        private readonly ArregloDinamico<CheckBox> _chkTamanos = new ArregloDinamico<CheckBox>();
        private readonly ProgressBar _barra = new ProgressBar { Width = 360, Height = 20, Minimum = 0, Maximum = 100, Margin = new Padding(8, 8, 3, 3) };
        private readonly Label _lblEstado = Ui.Etiqueta("Listo. Elige qué ejecutar y pulsa «Ejecutar».");
        private readonly Button _btnEjecutar;
        private readonly Button _btnCancelar;

        // Comparativas
        private readonly ComboBox _cmbComparativa = Ui.Combo(380);
        private readonly DataGridView _tablaComparativa = Ui.Tabla();
        private readonly DataGridView _tablaEspacio = Ui.Tabla();
        private readonly DataGridView _tablaGanadores = Ui.Tabla();
        private readonly Label _lblNota = Ui.Etiqueta("");

        // Memoria dinámica: los resultados crecen conforme llegan, sin tamaño fijo
        private ArregloDinamico<ResultadoMedicion> _resultados = new ArregloDinamico<ResultadoMedicion>();
        private CancellationTokenSource? _cancelacion;

        private sealed class VistaGrafica
        {
            public string Nombre = "";
            public string Prueba = "";
            public MetricaBanco Metrica;
            public bool UsaCriterio;
            public string Unidad = "";
        }

        private static readonly VistaGrafica[] Vistas =
        {
            new VistaGrafica { Nombre = "Ordenamiento: tiempo (ms)", Prueba = "Ordenamiento", Metrica = MetricaBanco.TiempoMs, UsaCriterio = true, Unidad = "ms" },
            new VistaGrafica { Nombre = "Ordenamiento: comparaciones", Prueba = "Ordenamiento", Metrica = MetricaBanco.Comparaciones, UsaCriterio = true, Unidad = "comparaciones" },
            new VistaGrafica { Nombre = "Ordenamiento: memoria auxiliar (bytes)", Prueba = "Ordenamiento", Metrica = MetricaBanco.BytesAuxiliares, UsaCriterio = true, Unidad = "bytes" },
            new VistaGrafica { Nombre = "Búsqueda: tiempo de las consultas (ms)", Prueba = "Búsqueda", Metrica = MetricaBanco.TiempoMs, Unidad = "ms" },
            new VistaGrafica { Nombre = "Búsqueda: comparaciones por consulta", Prueba = "Búsqueda", Metrica = MetricaBanco.Comparaciones, Unidad = "comparaciones" },
            new VistaGrafica { Nombre = "Estructuras: tiempo de construcción (ms)", Prueba = "Estructuras", Metrica = MetricaBanco.TiempoMs, Unidad = "ms" },
            new VistaGrafica { Nombre = "Estructuras: memoria retenida (bytes)", Prueba = "Estructuras", Metrica = MetricaBanco.Bytes, Unidad = "bytes" }
        };

        public UcBenchmark()
        {
            Dock = DockStyle.Fill;

            foreach (var v in Vistas) _cmbVista.Items.Add(v.Nombre);
            _cmbVista.SelectedIndex = 0;
            _cmbCriterio.Items.AddRange(new object[] { "Peso", "CodigoPostal", "Urgencia" });
            _cmbCriterio.SelectedIndex = 0;
            _cmbComparativa.Items.AddRange(new object[]
            {
                "Ordenamiento · tiempo (ms)", "Ordenamiento · comparaciones", "Ordenamiento · memoria auxiliar",
                "Búsqueda · tiempo (ms)", "Búsqueda · comparaciones",
                "Estructuras · tiempo (ms)", "Estructuras · memoria retenida"
            });
            _cmbComparativa.SelectedIndex = 0;
            _cmbVista.SelectedIndexChanged += (_, __) => ActualizarGrafica();
            _cmbCriterio.SelectedIndexChanged += (_, __) => { ActualizarGrafica(); ActualizarComparativa(); };
            _cmbComparativa.SelectedIndexChanged += (_, __) => ActualizarComparativa();
            _chkLog.CheckedChanged += (_, __) => ActualizarGrafica();

            _btnEjecutar = Ui.Boton("Ejecutar", async (_, __) => await EjecutarAsync(), principal: true);
            _btnCancelar = Ui.Boton("Cancelar", (_, __) => _cancelacion?.Cancel());
            _btnCancelar.Enabled = false;

            var tamanos = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Margin = new Padding(0) };
            foreach (int n in ConfiguracionSistema.Actual.TamanosBenchmark)
            {
                var chk = new CheckBox { Text = "n = " + n.ToString("N0"), AutoSize = true, Checked = true, Tag = n, Margin = new Padding(8, 7, 3, 3) };
                _chkTamanos.Agregar(chk);
                tamanos.Controls.Add(chk);
            }

            // Pestaña 1: resultados y gráfica en vivo
            var panelGrafica = new Panel { Dock = DockStyle.Fill };
            _grafica.Dock = DockStyle.Fill;
            panelGrafica.Controls.Add(_grafica);
            panelGrafica.Controls.Add(Ui.Fila(Ui.Etiqueta("Gráfica:"), _cmbVista, Ui.Etiqueta("Criterio:"), _cmbCriterio, _chkLog));
            var enVivo = Ui.Dividir(Ui.Grupo("Mediciones (aparecen conforme terminan)", _tabla), Ui.Grupo("Gráfica comparativa", panelGrafica), Orientation.Vertical, 720);

            // Pestaña 2: comparativas
            var panelComparativa = new Panel { Dock = DockStyle.Fill };
            panelComparativa.Controls.Add(_tablaComparativa);
            panelComparativa.Controls.Add(Ui.Fila(Ui.Etiqueta("Tabla:"), _cmbComparativa, _lblNota));

            var pestanas = new TabControl { Dock = DockStyle.Fill, Font = Ui.Fuente };
            AgregarPestana(pestanas, "En vivo", enVivo);
            AgregarPestana(pestanas, "Comparativas (n contra algoritmo)", panelComparativa);
            AgregarPestana(pestanas, "Tiempo contra espacio", _tablaEspacio);
            AgregarPestana(pestanas, "Ganadores por prueba", _tablaGanadores);

            Controls.Add(pestanas);
            Controls.Add(Ui.Fila(_btnEjecutar, _btnCancelar, _barra, _lblEstado,
                Ui.Boton("Exportar CSV…", (_, __) => Ui.Ejecutar(this, Exportar)),
                Ui.Boton("Limpiar", (_, __) => Limpiar())));
            Controls.Add(Ui.Fila(Ui.Etiqueta("Ejecutar:"), _chkOrdenar, _chkBuscar, _chkEstructuras, _chkInsercion, Ui.Etiqueta("   Tamaños:"), tamanos));
        }

        private static void AgregarPestana(TabControl pestanas, string titulo, Control contenido)
        {
            var pagina = new TabPage(titulo) { BackColor = Ui.Fondo, Padding = new Padding(6) };
            contenido.Dock = DockStyle.Fill;
            pagina.Controls.Add(contenido);
            pestanas.TabPages.Add(pagina);
        }

        private int[] TamanosElegidos()
        {
            var elegidos = new ArregloDinamico<int>();
            foreach (var chk in _chkTamanos) if (chk.Checked) elegidos.Agregar((int)chk.Tag!);
            return elegidos.ACopiaArreglo();
        }

        /// <summary>Corre el banco en un hilo de fondo para que la ventana no se congele; cada resultado llega a la pantalla en cuanto existe.</summary>
        private async Task EjecutarAsync()
        {
            bool ordenar = _chkOrdenar.Checked, buscar = _chkBuscar.Checked, estructuras = _chkEstructuras.Checked;
            if (!ordenar && !buscar && !estructuras) { _lblEstado.Text = "Marca al menos una prueba."; return; }
            var tamanos = TamanosElegidos();
            if (tamanos.Length == 0) { _lblEstado.Text = "Marca al menos un tamaño."; return; }

            if (_chkInsercion.Checked && ordenar && Array.Exists(tamanos, t => t >= 100_000))
            {
                var r = MessageBox.Show(this, "Inserción es O(n²): con 100,000 datos puede tardar casi medio minuto por criterio. ¿Incluirla?\n" +
                                              "(Sí = incluirla · No = ejecutar sin Inserción · Cancelar = no ejecutar)",
                                        "Algoritmo cuadrático", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                _chkInsercion.Checked = r == DialogResult.Yes;
            }

            SetEjecutando(true);
            _cancelacion = new CancellationTokenSource();
            var token = _cancelacion.Token;
            var banco = new BancoPruebas { IncluirInsercion = _chkInsercion.Checked, Tamanos = tamanos };
            banco.Avance += p => AlUI(() => MostrarAvance(p));
            banco.ResultadoListo += r => AlUI(() => AgregarResultado(r));

            try
            {
                await Task.Run(() => banco.Ejecutar(ordenar, buscar, estructuras, 0, token));
                _lblEstado.Text = $"Terminado: {_resultados.Cantidad} mediciones acumuladas.";
            }
            catch (OperationCanceledException)
            {
                _lblEstado.Text = $"Cancelado. Se conservan las {_resultados.Cantidad} mediciones ya terminadas.";
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is OutOfMemoryException || ex is ArgumentException)
            {
                // Punto débil documentado: con tamaños muy grandes puede agotarse la RAM. Se informa y se conserva lo medido.
                _lblEstado.Text = "Se detuvo: " + ex.Message + " · Reduce los tamaños en config/logistica.config.json (TamanosBenchmark).";
            }
            finally
            {
                _cancelacion.Dispose();
                _cancelacion = null;
                SetEjecutando(false);
                ActualizarComparativa();
                ActualizarResumenes();
            }
        }

        private void AlUI(Action accion)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired) BeginInvoke(accion); else accion();
        }

        private void SetEjecutando(bool ejecutando)
        {
            _btnEjecutar.Enabled = !ejecutando;
            _btnCancelar.Enabled = ejecutando;
            _chkOrdenar.Enabled = _chkBuscar.Enabled = _chkEstructuras.Enabled = _chkInsercion.Enabled = !ejecutando;
            foreach (var chk in _chkTamanos) chk.Enabled = !ejecutando;
            if (!ejecutando) _barra.Style = ProgressBarStyle.Blocks;
        }

        private void MostrarAvance(ProgresoBanco p)
        {
            _barra.Style = p.Indeterminado ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
            if (!p.Indeterminado) _barra.Value = Math.Max(0, Math.Min(100, (int)Math.Round(p.Porcentaje)));
            _lblEstado.Text = $"{p.PasosHechos}/{p.PasosTotales} · {p.Mensaje}";
        }

        /// <summary>Muestra una medición apenas termina: una fila nueva y la gráfica actualizada.</summary>
        private void AgregarResultado(ResultadoMedicion r)
        {
            _resultados.Agregar(r);
            AgregarFila(r);
            ActualizarGrafica();
        }

        private void AgregarFila(ResultadoMedicion r)
        {
            int fila = _tabla.Rows.Add(r.Prueba, r.Algoritmo, r.Criterio, r.N.ToString("N0"), r.TiempoMs.ToString("N3"), r.CpuMs.ToString("N2"),
                                       r.Comparaciones.ToString("N1"), r.Teorico.ToString("N0"), r.Complejidad,
                                       r.BytesAuxiliares == 0 && r.Bytes == 0 ? "" : ResumenBanco.FormatoBytes(r.BytesAuxiliares > 0 ? r.BytesAuxiliares : r.Bytes),
                                       r.EspacioTeorico);
            _tabla.FirstDisplayedScrollingRowIndex = Math.Max(0, fila - 3);
        }

        private void Limpiar()
        {
            if (_cancelacion != null) return;
            _resultados = new ArregloDinamico<ResultadoMedicion>();
            _tabla.Rows.Clear();
            _barra.Value = 0;
            _lblEstado.Text = "Resultados borrados.";
            ActualizarGrafica();
            ActualizarComparativa();
            ActualizarResumenes();
        }

        private void ActualizarGrafica()
        {
            _grafica.Limpiar();
            _grafica.EscalaLogaritmica = _chkLog.Checked;
            var vista = Vistas[Math.Max(0, _cmbVista.SelectedIndex)];
            string criterio = _cmbCriterio.SelectedItem?.ToString() ?? "Peso";
            _grafica.Titulo = vista.Nombre + (vista.UsaCriterio ? $" · criterio {criterio}" : "");
            _grafica.EtiquetaY = vista.Unidad;

            var algoritmos = new ArregloDinamico<string>();
            foreach (var r in _resultados)
                if (r.Prueba == vista.Prueba && (!vista.UsaCriterio || r.Criterio == criterio) && algoritmos.BuscarIndice(a => a == r.Algoritmo) < 0)
                    algoritmos.Agregar(r.Algoritmo);

            foreach (var algoritmo in algoritmos)
            {
                var puntos = new ArregloDinamico<PointF>();
                foreach (var r in _resultados)
                {
                    if (r.Algoritmo != algoritmo || r.Prueba != vista.Prueba) continue;
                    if (vista.UsaCriterio && r.Criterio != criterio) continue;
                    puntos.Agregar(new PointF(r.N, (float)Valor(r, vista.Metrica)));
                }
                if (!puntos.EstaVacio) _grafica.AgregarSerie(algoritmo, puntos);
            }
        }

        private static double Valor(ResultadoMedicion r, MetricaBanco m) => m switch
        {
            MetricaBanco.TiempoMs => r.TiempoMs,
            MetricaBanco.CpuMs => r.CpuMs,
            MetricaBanco.Comparaciones => r.Comparaciones,
            MetricaBanco.BytesAuxiliares => r.BytesAuxiliares,
            _ => r.Bytes
        };

        private void ActualizarComparativa()
        {
            string criterio = _cmbCriterio.SelectedItem?.ToString() ?? "Peso";
            var (prueba, metrica, usaCriterio) = _cmbComparativa.SelectedIndex switch
            {
                0 => ("Ordenamiento", MetricaBanco.TiempoMs, true),
                1 => ("Ordenamiento", MetricaBanco.Comparaciones, true),
                2 => ("Ordenamiento", MetricaBanco.BytesAuxiliares, true),
                3 => ("Búsqueda", MetricaBanco.TiempoMs, false),
                4 => ("Búsqueda", MetricaBanco.Comparaciones, false),
                5 => ("Estructuras", MetricaBanco.TiempoMs, false),
                _ => ("Estructuras", MetricaBanco.Bytes, false)
            };
            var resumen = ResumenBanco.Comparativa(_resultados, prueba, metrica, usaCriterio ? criterio : null);
            Mostrar(_tablaComparativa, resumen);
            _lblNota.Text = "   " + resumen.Titulo + (usaCriterio ? $" (criterio {criterio}; cámbialo en la pestaña En vivo)" : "");
        }

        private void ActualizarResumenes()
        {
            Mostrar(_tablaEspacio, ResumenBanco.TiempoVsEspacio(_resultados));
            Mostrar(_tablaGanadores, ResumenBanco.Ganadores(_resultados));
        }

        private static void Mostrar(DataGridView tabla, TablaResumen resumen)
        {
            tabla.SuspendLayout();
            tabla.Rows.Clear();
            tabla.Columns.Clear();
            foreach (var c in resumen.Columnas) tabla.Columns.Add(c, c);
            foreach (var fila in resumen.Filas) tabla.Rows.Add((object[])fila);
            tabla.ResumeLayout();
        }

        private void Exportar()
        {
            if (_resultados.EstaVacio) throw new InvalidOperationException("Primero ejecuta alguna prueba.");
            using var dialogo = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "resultados_benchmark.csv" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(dialogo.FileName, BancoPruebas.ACsv(_resultados));
            _lblEstado.Text = "CSV exportado: " + dialogo.FileName;
        }

        public void Refrescar() { }
    }
}
