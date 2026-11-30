using System;
using System.Windows.Forms;
using Logistica.Servicios;

namespace Logistica.UI
{
    /// <summary>Pestaña "Auditoría": muestra la pila de operaciones (la cima arriba) y permite deshacer la última.</summary>
    [System.ComponentModel.DesignerCategory("Code")] // se edita como código, no con el diseñador
    public class UcAuditoria : UserControl, IVistaModulo
    {
        private readonly SistemaLogistico _sistema;
        private readonly Action _alCambiar;
        private readonly ListBox _lstPila = new ListBox { Font = Ui.FuenteMono, IntegralHeight = false, Dock = DockStyle.Fill };
        private readonly Label _lblCima = Ui.Etiqueta("");

        public UcAuditoria(SistemaLogistico sistema, Action alCambiar)
        {
            _sistema = sistema;
            _alCambiar = alCambiar;
            Dock = DockStyle.Fill;
            Padding = new Padding(8);

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(_lstPila);
            panel.Controls.Add(Ui.Fila(
                Ui.Boton("Deshacer última operación (Desapilar)", (_, __) => Ui.Ejecutar(this, Deshacer), principal: true),
                _lblCima));
            panel.Controls.Add(Ui.Fila(Ui.Etiqueta(
                "La pila guarda cada operación con la acción que la revierte. Deshacer siempre toma la CIMA (LIFO): " +
                "primero se revierte lo más reciente, así el sistema regresa a estados consistentes.")));
            Controls.Add(Ui.Grupo("Traza transaccional (Pila)", panel));
        }

        private void Deshacer()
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

        public void Refrescar()
        {
            _lstPila.BeginUpdate();
            _lstPila.Items.Clear();
            int i = 0;
            foreach (var r in _sistema.Auditoria.Historial())
            {
                _lstPila.Items.Add((i == 0 ? "CIMA → " : "       ") + r);
                if (++i >= 2_000) break; // con estrés de 100k altas solo se muestran las más recientes
            }
            _lstPila.EndUpdate();
            var cima = _sistema.Auditoria.VerUltima();
            _lblCima.Text = $"   {_sistema.Auditoria.Cantidad:N0} operaciones en la pila · Cima: {(cima == null ? "(vacía)" : cima.Operacion.ToString())}";
        }
    }
}
