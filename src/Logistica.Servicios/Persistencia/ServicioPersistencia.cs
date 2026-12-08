using System;
using System.IO;
using System.Text.Json;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>Resultado de importar pedidos: cuántos entraron, cuántos se omitieron, cuántos eran duplicados, y por qué.</summary>
    public sealed class ResultadoImportacion
    {
        public int Importados { get; internal set; }
        public int Omitidos { get; internal set; }
        public int Duplicados { get; internal set; }
        /// <summary>Un renglón por pedido que no entró, con su motivo (sirve de reporte de importación).</summary>
        public ArregloDinamico<string> Detalles { get; } = new ArregloDinamico<string>();

        public int TotalLeidos => Importados + Omitidos + Duplicados;
        public override string ToString() => $"{Importados} importados, {Duplicados} duplicados eliminados, {Omitidos} omitidos";
    }

    /// <summary>
    /// Guarda y carga datos en archivos JSON: solo los pedidos, o un escenario completo (red, flota, clientes y pedidos)
    /// para precargar la demostración o conservar una corrida para reportes futuros.
    /// </summary>
    /// <remarks>
    /// System.Text.Json solo convierte objetos a texto; no es una estructura de datos del proyecto.
    /// Al cargar, los pedidos se vuelven a registrar como nuevos (estado Recibido, guía nueva): el archivo funciona
    /// como respaldo de captura, no como fotografía del estado operativo. Los pedidos repetidos se descartan: queda solo uno.
    /// </remarks>
    public static class ServicioPersistencia
    {
        // ---------------- DTOs: solo datos, sin lógica ----------------

        public sealed class PedidoArchivo
        {
            public string Guia { get; set; } = "";
            public string ClienteId { get; set; } = "";
            public double PesoKg { get; set; }
            public double LargoCm { get; set; }
            public double AnchoCm { get; set; }
            public double AltoCm { get; set; }
            public string Descripcion { get; set; } = "";
            public string OrigenId { get; set; } = "";
            public string NodoDestinoId { get; set; } = "";
            public string Servicio { get; set; } = "";
            public string Estado { get; set; } = "";
            public DateTime FechaRegistro { get; set; }
        }

        public sealed class ClienteArchivo
        {
            public string Id { get; set; } = "";
            public string Nombre { get; set; } = "";
            public string Telefono { get; set; } = "";
            public string Direccion { get; set; } = "";
            public string CodigoPostal { get; set; } = "";
        }

        public sealed class NodoArchivo
        {
            public string Id { get; set; } = "";
            public string Nombre { get; set; } = "";
            public string Tipo { get; set; } = "";
            public string CodigoPostal { get; set; } = "";
            public double X { get; set; }
            public double Y { get; set; }
        }

        public sealed class ConexionArchivo
        {
            public string OrigenId { get; set; } = "";
            public string DestinoId { get; set; } = "";
            public double DistanciaKm { get; set; }
        }

        public sealed class VehiculoArchivo
        {
            public string Placa { get; set; } = "";
            public string Descripcion { get; set; } = "";
            public double CapacidadKg { get; set; }
            public double CapacidadVolumenCm3 { get; set; }
            public string UbicacionId { get; set; } = "";
            public string Estado { get; set; } = nameof(EstadoVehiculo.Disponible);
        }

        public sealed class EscenarioArchivo
        {
            public int Version { get; set; } = 1;
            public string Nombre { get; set; } = "";
            public DateTime FechaGuardado { get; set; }
            public string AlmacenPredeterminadoId { get; set; } = "";
            public ClienteArchivo[] Clientes { get; set; } = Array.Empty<ClienteArchivo>();
            public NodoArchivo[] Nodos { get; set; } = Array.Empty<NodoArchivo>();
            public ConexionArchivo[] Conexiones { get; set; } = Array.Empty<ConexionArchivo>();
            public VehiculoArchivo[] Vehiculos { get; set; } = Array.Empty<VehiculoArchivo>();
            public PedidoArchivo[] Pedidos { get; set; } = Array.Empty<PedidoArchivo>();
        }

        private static readonly JsonSerializerOptions Opciones = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // acentos legibles en el archivo
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        // ============================== SOLO PEDIDOS ==============================

        public static void Guardar(SistemaLogistico sistema, string ruta) =>
            Escribir(ruta, ConvertirPedidos(sistema));

        /// <returns>Cuántos pedidos se importaron y cuántos se omitieron (duplicados incluidos).</returns>
        public static (int importados, int omitidos) Cargar(SistemaLogistico sistema, string ruta)
        {
            var r = ImportarPedidos(sistema, ruta);
            return (r.Importados, r.Omitidos + r.Duplicados);
        }

        /// <summary>Importa los pedidos pendientes de un archivo JSON y devuelve el detalle de lo que no entró.</summary>
        public static ResultadoImportacion ImportarPedidos(SistemaLogistico sistema, string ruta)
        {
            if (!File.Exists(ruta)) throw new FileNotFoundException("No se encontró el archivo de pedidos.", ruta);
            var datos = JsonSerializer.Deserialize<PedidoArchivo[]>(File.ReadAllText(ruta), Opciones) ?? Array.Empty<PedidoArchivo>();
            return ImportarPedidos(sistema, datos);
        }

        private static ResultadoImportacion ImportarPedidos(SistemaLogistico sistema, PedidoArchivo[] datos)
        {
            var resultado = new ResultadoImportacion();
            foreach (var d in datos)
            {
                try
                {
                    if (d.Estado == nameof(EstadoPedido.Cancelado) || d.Estado == nameof(EstadoPedido.Entregado))
                    {
                        resultado.Omitidos++;
                        resultado.Detalles.Agregar($"{d.Guia}: ya estaba {d.Estado}; solo se reimporta lo pendiente.");
                        continue;
                    }
                    var servicio = Enum.Parse<TipoServicio>(d.Servicio);
                    sistema.RegistrarPedido(d.ClienteId, d.PesoKg, d.LargoCm, d.AnchoCm, d.AltoCm, d.Descripcion, d.NodoDestinoId,
                                            servicio, string.IsNullOrWhiteSpace(d.OrigenId) ? null : d.OrigenId);
                    resultado.Importados++;
                }
                catch (PedidoDuplicadoException ex)
                {
                    resultado.Duplicados++;
                    resultado.Detalles.Agregar($"{d.Guia}: duplicado de {ex.GuiaExistente}; se conserva solo uno.");
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.Collections.Generic.KeyNotFoundException
                                            || ex is FormatException)
                {
                    resultado.Omitidos++; // un renglón dañado no detiene la importación
                    resultado.Detalles.Agregar($"{d.Guia}: {ex.Message}");
                }
            }
            return resultado;
        }

        private static PedidoArchivo[] ConvertirPedidos(SistemaLogistico sistema)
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
                    OrigenId = p.Paquete.OrigenId,
                    NodoDestinoId = p.Paquete.NodoDestinoId,
                    Servicio = p.Servicio.ToString(),
                    Estado = p.Estado.ToString(),
                    FechaRegistro = p.FechaRegistro
                };
            }
            return datos;
        }

        // ============================== ESCENARIO COMPLETO ==============================

        /// <summary>Guarda red, flota, clientes y pedidos en un solo JSON.</summary>
        public static void GuardarEscenario(SistemaLogistico sistema, string ruta, string nombre = "Escenario")
        {
            var nodos = sistema.Ruteo.Nodos();
            var archivoNodos = new NodoArchivo[nodos.Cantidad];
            for (int i = 0; i < nodos.Cantidad; i++)
            {
                var n = nodos[i];
                archivoNodos[i] = new NodoArchivo { Id = n.Id, Nombre = n.Nombre, Tipo = n.Tipo.ToString(), CodigoPostal = n.CodigoPostal, X = n.X, Y = n.Y };
            }

            var conexiones = sistema.Ruteo.Conexiones;
            var archivoConexiones = new ConexionArchivo[conexiones.Cantidad];
            for (int i = 0; i < conexiones.Cantidad; i++)
                archivoConexiones[i] = new ConexionArchivo { OrigenId = conexiones[i].OrigenId, DestinoId = conexiones[i].DestinoId, DistanciaKm = conexiones[i].DistanciaKm };

            var vehiculos = sistema.Flota.Vehiculos;
            var archivoVehiculos = new VehiculoArchivo[vehiculos.Cantidad];
            for (int i = 0; i < vehiculos.Cantidad; i++)
            {
                var v = vehiculos[i];
                archivoVehiculos[i] = new VehiculoArchivo
                {
                    Placa = v.Placa, Descripcion = v.Descripcion, CapacidadKg = v.CapacidadKg, CapacidadVolumenCm3 = v.CapacidadVolumenCm3,
                    UbicacionId = v.UbicacionId, Estado = v.Estado == EstadoVehiculo.EnRuta ? nameof(EstadoVehiculo.Disponible) : v.Estado.ToString()
                };
            }

            var clientes = sistema.Clientes;
            var archivoClientes = new ClienteArchivo[clientes.Cantidad];
            for (int i = 0; i < clientes.Cantidad; i++)
            {
                var c = clientes[i];
                archivoClientes[i] = new ClienteArchivo { Id = c.Id, Nombre = c.Nombre, Telefono = c.Telefono, Direccion = c.Direccion, CodigoPostal = c.CodigoPostal };
            }

            Escribir(ruta, new EscenarioArchivo
            {
                Nombre = nombre,
                FechaGuardado = DateTime.Now,
                AlmacenPredeterminadoId = sistema.IdAlmacenSalida,
                Clientes = archivoClientes,
                Nodos = archivoNodos,
                Conexiones = archivoConexiones,
                Vehiculos = archivoVehiculos,
                Pedidos = ConvertirPedidos(sistema)
            });
        }

        /// <summary>
        /// Construye un sistema nuevo a partir de un escenario JSON. Los vehículos que estaban en ruta se cargan disponibles
        /// y los pedidos pendientes se registran de nuevo (los repetidos se descartan).
        /// </summary>
        /// <exception cref="InvalidOperationException">Si el escenario no trae ningún almacén.</exception>
        public static (SistemaLogistico sistema, ResultadoImportacion importacion) CargarEscenario(
            string ruta, bool bufferEstatico = true, int capacidadBuffer = 0)
        {
            if (!File.Exists(ruta)) throw new FileNotFoundException("No se encontró el archivo de escenario.", ruta);
            var e = JsonSerializer.Deserialize<EscenarioArchivo>(File.ReadAllText(ruta), Opciones)
                    ?? throw new InvalidOperationException("El archivo de escenario está vacío.");
            if (capacidadBuffer <= 0) capacidadBuffer = ConfiguracionSistema.Actual.CapacidadBufferEstatico;

            var nodos = new ArregloDinamico<NodoDistribucion>(Math.Max(1, e.Nodos.Length));
            foreach (var n in e.Nodos)
                nodos.Agregar(new NodoDistribucion(n.Id, n.Nombre, Enum.Parse<TipoNodo>(n.Tipo), n.CodigoPostal, n.X, n.Y));
            var conexiones = new ArregloDinamico<ConexionVial>(Math.Max(1, e.Conexiones.Length));
            foreach (var c in e.Conexiones) conexiones.Agregar(new ConexionVial(c.OrigenId, c.DestinoId, c.DistanciaKm));
            var ruteo = new ServicioRuteo(nodos, conexiones);

            var flota = new Flota();
            foreach (var v in e.Vehiculos)
            {
                var vehiculo = new Vehiculo(v.Placa, v.Descripcion, v.CapacidadKg, v.UbicacionId, v.CapacidadVolumenCm3);
                var estado = Enum.Parse<EstadoVehiculo>(v.Estado);
                if (estado == EstadoVehiculo.EnReparacion) vehiculo.RestaurarEstado(estado, v.UbicacionId);
                flota.Agregar(vehiculo);
            }

            string predeterminado = e.AlmacenPredeterminadoId;
            if (string.IsNullOrWhiteSpace(predeterminado) || !ruteo.ExisteNodo(predeterminado))
            {
                predeterminado = "";
                foreach (var n in nodos) if (n.EsAlmacen) { predeterminado = n.Id; break; }
            }
            if (predeterminado.Length == 0) throw new InvalidOperationException("El escenario no tiene ningún almacén.");

            Func<IBufferRecepcion<Pedido>> fabrica = bufferEstatico
                ? () => new ColaCircular<Pedido>(capacidadBuffer)
                : () => new ColaEnlazada<Pedido>();
            var sistema = new SistemaLogistico(ruteo, flota, fabrica(), predeterminado, fabricaBuffer: fabrica);
            foreach (var c in e.Clientes)
                sistema.RegistrarCliente(new Cliente(c.Id, c.Nombre, c.Telefono, c.Direccion, c.CodigoPostal));
            return (sistema, ImportarPedidos(sistema, e.Pedidos));
        }

        private static void Escribir<T>(string ruta, T contenido)
        {
            string? carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta));
            if (!string.IsNullOrEmpty(carpeta)) Directory.CreateDirectory(carpeta);
            File.WriteAllText(ruta, JsonSerializer.Serialize(contenido, Opciones));
        }
    }
}
