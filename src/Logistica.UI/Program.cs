using System;
using System.Windows.Forms;
using Logistica.Servicios;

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

            // Datos fijos: se leen de config/logistica.config.json (si falta o es inválido, se usan los valores por omisión)
            string? rutaConfig = null;
            try
            {
                rutaConfig = ServicioConfiguracion.CargarYAplicar();
            }
            catch (Exception ex) when (ex is ArgumentException || ex is System.IO.IOException || ex is System.Text.Json.JsonException)
            {
                MessageBox.Show("No se pudo leer la configuración; se usan los valores por omisión.\n" + ex.Message,
                                "Configuración", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            Application.Run(new FrmPrincipal(rutaConfig));
        }
    }
}
