using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>
    /// Módulo "Auditoría": muestra la pila de operaciones (cima arriba). Permite selección múltiple:
    /// «Deshacer hasta lo seleccionado» revierte en orden LIFO desde la cima hasta la operación más antigua marcada.
    /// También exporta la bitácora a CSV o JSON para auditoría externa.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcAuditoria : UserControl, IVistaModulo
    {
        private const int MaximoFilasVisibles = 2_000; // con estrés de 100k altas solo se muestran las más recientes

        private readonly SistemaLogistico _sistema;
        private readonly Action _alCambiar;
        private readonly DataGridView _tabla = Ui.TablaConfigurable(true, "Posición", "Hora", "Operación", "Guía / referencia", "Descripción");
        private readonly Label _lblCima = Ui.Etiqueta("");

        public UcAuditoria(SistemaLogistico sistema, Action alCambiar)
        {
            _sistema = sistema;
            _alCambiar = alCambiar;
            Dock = DockStyle.Fill;
            _tabla.Columns[4].FillWeight = 280;

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(_tabla);
            panel.Controls.Add(Ui.Fila(
                Ui.Boton("Deshacer última", (_, __) => Ui.Ejecutar(this, DeshacerUltima), principal: true),
                Ui.Boton("Deshacer hasta lo seleccionado", (_, __) => Ui.Ejecutar(this, DeshacerHastaSeleccion)),
                Ui.Boton("Exportar CSV…", (_, __) => Ui.Ejecutar(this, () => Exportar(csv: true))),
                Ui.Boton("Exportar JSON…", (_, __) => Ui.Ejecutar(this, () => Exportar(csv: false))),
                _lblCima));
            panel.Controls.Add(Ui.Fila(Ui.Etiqueta(
                "La pila guarda cada operación con la acción que la revierte. Deshacer siempre toma la CIMA (LIFO): primero se revierte lo más " +
                "reciente. Marca varias filas (Ctrl/Mayús) para deshacer de una vez todo lo que está por encima de la más antigua marcada.")));
            Controls.Add(Ui.Grupo("Traza transaccional (pila de auditoría)", panel));
        }

        private void DeshacerUltima()
        {
            var registro = _sistema.Deshacer();
            if (registro == null)
            {
                MessageBox.Show(this, "La pila está vacía: no hay operaciones que deshacer.", "Auditoría");
                return;
            }
            MessageBox.Show(this, $"Se revirtió: {registro.Operacion} · {registro.GuiaPedido}\n{registro.Descripcion}", "Operación revertida");
            _alCambiar();
        }

        private void DeshacerHastaSeleccion()
        {
            if (_tabla.SelectedRows.Count == 0) throw new InvalidOperationException("Selecciona al menos una operación de la lista.");
            int masAntigua = 0;
            foreach (DataGridViewRow fila in _tabla.SelectedRows) masAntigua = Math.Max(masAntigua, fila.Index);
            int cantidad = masAntigua + 1; // la cima es la fila 0
            var r = MessageBox.Show(this, $"Se revertirán {cantidad} operación(es), de la más reciente a la seleccionada. ¿Continuar?",
                                    "Deshacer varias", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
            int revertidas = _sistema.Deshacer(cantidad);
            MessageBox.Show(this, $"Operaciones revertidas: {revertidas}.", "Auditoría");
            _alCambiar();
        }

        private void Exportar(bool csv)
        {
            using var dialogo = new SaveFileDialog
            {
                Filter = csv ? "CSV (*.csv)|*.csv" : "JSON (*.json)|*.json",
                FileName = "auditoria" + (csv ? ".csv" : ".json")
            };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;

            var filas = new ArregloDinamico<object>();
            var sb = new StringBuilder("Posicion,Fecha,Operacion,Referencia,Descripcion" + Environment.NewLine);
            int i = 0;
            foreach (var r in _sistema.Auditoria.Historial())
            {
                i++;
                filas.Agregar(new { Posicion = i, Fecha = r.Fecha, Operacion = r.Operacion.ToString(), Referencia = r.GuiaPedido, Descripcion = r.Descripcion });
                sb.AppendLine($"{i},{r.Fecha:yyyy-MM-dd HH:mm:ss},{r.Operacion},{Escapar(r.GuiaPedido)},{Escapar(r.Descripcion)}");
            }
            if (csv) File.WriteAllText(dialogo.FileName, sb.ToString(), new UTF8Encoding(true));
            else
            {
                var opciones = new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                };
                File.WriteAllText(dialogo.FileName, System.Text.Json.JsonSerializer.Serialize(filas.ACopiaArreglo(), opciones), new UTF8Encoding(false));
            }
            MessageBox.Show(this, $"Se exportaron {i:N0} operaciones a:\n{dialogo.FileName}", "Auditoría exportada");
        }

        private static string Escapar(string texto) => "\"" + texto.Replace("\"", "\"\"") + "\"";

        public void Refrescar()
        {
            _tabla.SuspendLayout();
            _tabla.Rows.Clear();
            int i = 0;
            foreach (var r in _sistema.Auditoria.Historial())
            {
                _tabla.Rows.Add(i == 0 ? "CIMA" : (i + 1).ToString(), r.Fecha.ToString("HH:mm:ss"), r.Operacion, r.GuiaPedido, r.Descripcion);
                if (++i >= MaximoFilasVisibles) break;
            }
            _tabla.ResumeLayout();
            var cima = _sistema.Auditoria.VerUltima();
            _lblCima.Text = $"   {_sistema.Auditoria.Cantidad:N0} operaciones · Cima: {(cima == null ? "(vacía)" : cima.Operacion.ToString())}";
        }
    }
}
