using System;
using System.IO;
using System.Text.Json;
using Logistica.Dominio;

namespace Logistica.Servicios
{
    /// <summary>
    /// Lee y guarda <c>config/logistica.config.json</c>: los datos fijos del sistema (límites de peso y volumen,
    /// umbrales de prioridad, tamaños del banco de pruebas…). Si el archivo no existe se usan los valores por omisión.
    /// </summary>
    public static class ServicioConfiguracion
    {
        public const string CarpetaConfig = "config";
        public const string NombreArchivo = "logistica.config.json";

        private static readonly JsonSerializerOptions Opciones = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // acentos legibles en el archivo
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        /// <summary>Busca el archivo junto al ejecutable, en la carpeta actual o subiendo hasta 6 niveles (útil al correr desde Visual Studio).</summary>
        public static string? BuscarArchivo(string nombreCarpeta = CarpetaConfig, string nombreArchivo = NombreArchivo)
        {
            foreach (var inicio in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                var carpeta = new DirectoryInfo(inicio);
                for (int nivel = 0; carpeta != null && nivel <= MaximoNivelesBusqueda; nivel++, carpeta = carpeta.Parent)
                {
                    string candidato = Path.Combine(carpeta.FullName, nombreCarpeta, nombreArchivo);
                    if (File.Exists(candidato)) return candidato;
                }
            }
            return null;
        }

        private const int MaximoNivelesBusqueda = 6;

        /// <exception cref="JsonException">Si el archivo no es JSON válido.</exception>
        /// <exception cref="ArgumentException">Si algún valor es inválido.</exception>
        public static ConfiguracionSistema Cargar(string ruta)
        {
            if (!File.Exists(ruta)) return new ConfiguracionSistema();
            var configuracion = JsonSerializer.Deserialize<ConfiguracionSistema>(File.ReadAllText(ruta), Opciones)
                                ?? new ConfiguracionSistema();
            configuracion.Validar();
            return configuracion;
        }

        public static void Guardar(ConfiguracionSistema configuracion, string ruta)
        {
            configuracion.Validar();
            string? carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta));
            if (!string.IsNullOrEmpty(carpeta)) Directory.CreateDirectory(carpeta);
            File.WriteAllText(ruta, JsonSerializer.Serialize(configuracion, Opciones));
        }

        /// <summary>Busca, carga y deja vigente la configuración. Devuelve la ruta usada (null = valores por omisión).</summary>
        public static string? CargarYAplicar()
        {
            string? ruta = BuscarArchivo();
            ConfiguracionSistema.Establecer(ruta == null ? new ConfiguracionSistema() : Cargar(ruta));
            return ruta;
        }
    }
}
