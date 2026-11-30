using System;
using System.Windows.Forms;

namespace Logistica.UI
{
    internal static class Program
    {
        /// <summary>Punto de entrada de la aplicación de escritorio.</summary>
        [STAThread]
        private static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Último recurso: cualquier error no previsto se informa en lugar de cerrar la aplicación sin aviso.
            Application.ThreadException += (_, e) =>
                MessageBox.Show(e.Exception.Message, "Error inesperado", MessageBoxButtons.OK, MessageBoxIcon.Error);

            Application.Run(new FrmPrincipal());
        }
    }
}
