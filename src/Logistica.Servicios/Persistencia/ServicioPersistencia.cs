using System;
using System.IO;
using System.Text.Json;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Guarda y carga los pedidos del catálogo en un archivo JSON.
    /// System.Text.Json solo convierte objetos a texto; no es una estructura de datos del proyecto.
    /// </summary>
    /// <remarks>
    /// Al cargar, los pedidos se vuelven a registrar como nuevos (estado Recibido, guía nueva):
    /// el archivo funciona como respaldo de captura, no como fotografía del estado operativo.
    /// </remarks>
    public static class ServicioPersistencia
    {
        /// <summary>Formato plano del archivo (DTO): solo datos, sin lógica.</summary>
        public sealed class PedidoArchivo
        {
            public string Guia { get; set; } = "";
            public string ClienteId { get; set; } = "";
            public double PesoKg { get; set; }
            public double LargoCm { get; set; }
            public double AnchoCm { get; set; }
            public double AltoCm { get; set; }
            public string Descripcion { get; set; } = "";
            public string NodoDestinoId { get; set; } = "";
            public string Servicio { get; set; } = "";
            public string Estado { get; set; } = "";
            public DateTime FechaRegistro { get; set; }
        }

        private static readonly JsonSerializerOptions Opciones = new JsonSerializerOptions { WriteIndented = true };

        public static void Guardar(SistemaLogistico sistema, string ruta)
        {
            var pedidos = sistema.Catalogo.ListarOrdenados();
            var datos = new PedidoArchivo[pedidos.Cantidad];
            for (int i = 0; i < pedidos.Cantidad; i++)
            {
                var p = pedidos[i];
                datos[i] = new PedidoArchivo
                {
                    Guia = p.Id,
                    ClienteId = p.Cliente.Id,
                    PesoKg = p.Paquete.PesoKg,
                    LargoCm = p.Paquete.LargoCm,
                    AnchoCm = p.Paquete.AnchoCm,
                    AltoCm = p.Paquete.AltoCm,
                    Descripcion = p.Paquete.Descripcion,
                    NodoDestinoId = p.Paquete.NodoDestinoId,
                    Servicio = p.Servicio.ToString(),
                    Estado = p.Estado.ToString(),
                    FechaRegistro = p.FechaRegistro
                };
            }
            File.WriteAllText(ruta, JsonSerializer.Serialize(datos, Opciones));
        }

        /// <returns>Cuántos pedidos se importaron y cuántos se omitieron por datos inválidos.</returns>
        public static (int importados, int omitidos) Cargar(SistemaLogistico sistema, string ruta)
        {
            if (!File.Exists(ruta)) throw new FileNotFoundException("No se encontró el archivo de pedidos.", ruta);
            var datos = JsonSerializer.Deserialize<PedidoArchivo[]>(File.ReadAllText(ruta), Opciones)
                        ?? Array.Empty<PedidoArchivo>();
            int ok = 0, omitidos = 0;
            foreach (var d in datos)
            {
                try
                {
                    if (d.Estado == EstadoPedido.Cancelado.ToString() || d.Estado == EstadoPedido.Entregado.ToString())
                    {
                        omitidos++;
                        continue; // solo se reimporta lo que sigue pendiente
                    }
                    var servicio = Enum.Parse<TipoServicio>(d.Servicio);
                    sistema.RegistrarPedido(d.ClienteId, d.PesoKg, d.LargoCm, d.AnchoCm, d.AltoCm, d.Descripcion, d.NodoDestinoId, servicio);
                    ok++;
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.Collections.Generic.KeyNotFoundException)
                {
                    omitidos++; // un renglón dañado no detiene la importación
                }
            }
            return (ok, omitidos);
        }
    }
}
