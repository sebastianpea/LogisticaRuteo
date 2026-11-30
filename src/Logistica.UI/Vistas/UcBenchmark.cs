using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Pestaña "Banco de pruebas": ejecuta las mediciones con 10,000 / 50,000 / 100,000 elementos en segundo plano,
    /// muestra la tabla de resultados y grafica tiempo y comparaciones (empírico contra teórico).
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcBenchmark : UserControl, IVistaModulo
    {
        private readonly DataGridView _tabla = Ui.Tabla("Prueba", "Algoritmo", "Criterio", "N", "Tiempo ms", "CPU ms", "Comparaciones", "Teórico", "Complejidad", "Bytes");
        private readonly GraficaLineas _grafica = new GraficaLineas();
        private readonly ComboBox _cmbVista = Ui.Combo(300);
        private readonly ComboBox _cmbCriterio = Ui.Combo(140);
        private readonly CheckBox _chkLog = new CheckBox { Text = "Escala logarítmica", AutoSize = true, Margin = new Padding(8, 7, 3, 3), Checked = true };
        private readonly CheckBox _chkInsercion = new CheckBox { Text = "Incluir Inserción O(n²) (≈ 30 s más)", AutoSize = true, Margin = new Padding(8, 7, 3, 3), Checked = true };
        private readonly Label _lblEstado = Ui.Etiqueta("Listo.");
        private readonly Button _btnOrdenar;
        private readonly Button _btnBuscar;

        private ArregloDinamico<ResultadoMedicion> _resultados = new ArregloDinamico<ResultadoMedicion>();

        public UcBenchmark()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(8);

            _cmbVista.Items.AddRange(new object[]
            {
                "Ordenamiento: tiempo (ms)", "Ordenamiento: comparaciones vs n·log2(n)",
                "Búsqueda: tiempo de 2,000 consultas (ms)", "Búsqueda: comparaciones por consulta"
            });
            _cmbVista.SelectedIndex = 0;
            _cmbCriterio.Items.AddRange(new object[] { "Peso", "CodigoPostal", "Urgencia" });
            _cmbCriterio.SelectedIndex = 0;
            _cmbVista.SelectedIndexChanged += (_, __) => ActualizarGrafica();
            _cmbCriterio.SelectedIndexChanged += (_, __) => ActualizarGrafica();
            _chkLog.CheckedChanged += (_, __) => ActualizarGrafica();

            _btnOrdenar = Ui.Boton("Ejecutar ordenamientos", async (_, __) => await EjecutarAsync(ordenamientos: true), principal: true);
            _btnBuscar = Ui.Boton("Ejecutar búsquedas", async (_, __) => await EjecutarAsync(ordenamientos: false), principal: true);

            var panelGrafica = new Panel { Dock = DockStyle.Fill };
            _grafica.Dock = DockStyle.Fill;
            panelGrafica.Controls.Add(_grafica);
            panelGrafica.Controls.Add(Ui.Fila(Ui.Etiqueta("Gráfica:"), _cmbVista, Ui.Etiqueta("Criterio:"), _cmbCriterio, _chkLog));

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(Ui.Dividir(Ui.Grupo("Resultados", _tabla), Ui.Grupo("Gráfica comparativa", panelGrafica), Orientation.Vertical, 700));
            panel.Controls.Add(Ui.Fila(_btnOrdenar, _btnBuscar, _chkInsercion,
                Ui.Boton("Exportar CSV…", (_, __) => Ui.Ejecutar(this, Exportar)), _lblEstado));
            Controls.Add(panel);
        }

        /// <summary>Corre el banco en un hilo de fondo para que la ventana no se congele; el avance llega por IProgress.</summary>
        private async Task EjecutarAsync(bool ordenamientos)
        {
            _btnOrdenar.Enabled = _btnBuscar.Enabled = false;
            var progreso = new Progress<string>(m => _lblEstado.Text = m);
            var banco = new BancoPruebas { IncluirInsercion = _chkInsercion.Checked };
            banco.Progreso += m => ((IProgress<string>)progreso).Report(m);
            try
            {
                var nuevos = await Task.Run(() => ordenamientos ? banco.EjecutarOrdenamientos() : banco.EjecutarBusquedas());
                Combinar(nuevos, ordenamientos ? "Ordenamiento" : "Búsqueda");
                LlenarTabla();
                _cmbVista.SelectedIndex = ordenamientos ? 0 : 2;
                ActualizarGrafica();
                _lblEstado.Text = $"Terminado: {nuevos.Cantidad} mediciones.";
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is OutOfMemoryException)
            {
                _lblEstado.Text = "Error: " + ex.Message;
            }
            finally
            {
                _btnOrdenar.Enabled = _btnBuscar.Enabled = true;
            }
        }

        /// <summary>Reemplaza los resultados de un tipo de prueba y conserva los del otro.</summary>
        private void Combinar(ArregloDinamico<ResultadoMedicion> nuevos, string prueba)
        {
            var combinados = new ArregloDinamico<ResultadoMedicion>();
            foreach (var r in _resultados)
                if (prueba == "Ordenamiento" ? r.Prueba != "Ordenamiento" : r.Prueba == "Ordenamiento") combinados.Agregar(r);
            foreach (var r in nuevos) combinados.Agregar(r);
            _resultados = combinados;
        }

        private void LlenarTabla()
        {
            _tabla.Rows.Clear();
            foreach (var r in _resultados)
                _tabla.Rows.Add(r.Prueba, r.Algoritmo, r.Criterio, r.N.ToString("N0"), r.TiempoMs.ToString("N3"), r.CpuMs.ToString("N2"),
                                r.Comparaciones.ToString("N1"), r.Teorico.ToString("N0"), r.Complejidad, r.Bytes == 0 ? "" : r.Bytes.ToString("N0"));
        }

        private void ActualizarGrafica()
        {
            _grafica.Limpiar();
            _grafica.EscalaLogaritmica = _chkLog.Checked;
            int vista = _cmbVista.SelectedIndex;
            bool esOrdenamiento = vista <= 1;
            bool porComparaciones = vista == 1 || vista == 3;
            string criterio = _cmbCriterio.SelectedItem?.ToString() ?? "Peso";
            _grafica.Titulo = _cmbVista.SelectedItem?.ToString() + (esOrdenamiento ? $" · criterio {criterio}" : "");
            _grafica.EtiquetaY = porComparaciones ? "comparaciones" : "ms";

            var algoritmos = esOrdenamiento
                ? new[] { "QuickSort", "MergeSort", "HeapSort", "Insercion" }
                : new[] { "Secuencial", "Binaria", "ABB (AVL)", "Tabla Hash" };
            foreach (var algoritmo in algoritmos)
            {
                var puntos = new ArregloDinamico<PointF>();
                var teoricos = new ArregloDinamico<PointF>();
                foreach (var r in _resultados)
                {
                    if (r.Algoritmo != algoritmo || r.Prueba != (esOrdenamiento ? "Ordenamiento" : "Búsqueda")) continue;
                    if (esOrdenamiento && r.Criterio != criterio) continue;
                    puntos.Agregar(new PointF(r.N, (float)(porComparaciones ? r.Comparaciones : r.TiempoMs)));
                    teoricos.Agregar(new PointF(r.N, (float)r.Teorico));
                }
                if (puntos.EstaVacio) continue;
                _grafica.AgregarSerie(algoritmo, puntos);
                if (porComparaciones && esOrdenamiento && algoritmo == "QuickSort")
                    _grafica.AgregarSerie("n·log2(n) teórico", teoricos, punteada: true);
            }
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
