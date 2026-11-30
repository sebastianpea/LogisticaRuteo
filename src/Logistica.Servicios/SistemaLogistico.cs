using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Fachada del sistema: une catálogo, despacho, asignación de carga, ruteo y auditoría.
    /// La interfaz gráfica solo habla con esta clase (patrón Fachada), y cada operación que cambia
    /// el estado de un pedido se registra en la pila de auditoría junto con su forma de revertirse.
    /// </summary>
    public class SistemaLogistico
    {
        private readonly GeneradorGuias _guias;
        private readonly Func<DateTime> _reloj;
        private readonly TablaHash<string, Cliente> _clientes = new TablaHash<string, Cliente>(new FuncionHashFnv1a());
        private readonly ArregloDinamico<Cliente> _listaClientes = new ArregloDinamico<Cliente>();
        private readonly TablaHash<string, HojaDeRuta> _rutasActivas = new TablaHash<string, HojaDeRuta>(new FuncionHashFnv1a());

        public ServicioCatalogo Catalogo { get; }
        public ServicioDespacho Despacho { get; }
        public ServicioAsignacionCarga AsignacionCarga { get; }
        public ServicioRuteo Ruteo { get; }
        public ServicioAuditoria Auditoria { get; }
        public Flota Flota { get; }

        /// <summary>Id del almacén desde el que salen los vehículos.</summary>
        public string IdAlmacenSalida { get; }

        public SistemaLogistico(ServicioRuteo ruteo, Flota flota, IBufferRecepcion<Pedido> buffer,
                                string idAlmacenSalida, Func<DateTime>? reloj = null, int consecutivoGuias = 0)
        {
            Ruteo = ruteo ?? throw new ArgumentNullException(nameof(ruteo));
            Flota = flota ?? throw new ArgumentNullException(nameof(flota));
            Catalogo = new ServicioCatalogo();
            Despacho = new ServicioDespacho(buffer);
            AsignacionCarga = new ServicioAsignacionCarga(Despacho, Flota);
            Auditoria = new ServicioAuditoria();
            IdAlmacenSalida = idAlmacenSalida;
            Ruteo.ObtenerNodo(idAlmacenSalida); // valida que exista
            _reloj = reloj ?? (() => DateTime.Now);
            _guias = new GeneradorGuias(consecutivoGuias);
        }

        /// <summary>Crea el sistema con la red, flota y clientes de ejemplo de la empresa ficticia.</summary>
        /// <param name="bufferEstatico">true = cola circular de capacidad fija; false = cola enlazada dinámica.</param>
        public static SistemaLogistico CrearDemo(bool bufferEstatico = true, int capacidadBuffer = 50)
        {
            var nodos = GeneradorDatos.CrearNodos();
            var ruteo = new ServicioRuteo(nodos, GeneradorDatos.CrearConexiones(nodos));
            IBufferRecepcion<Pedido> buffer = bufferEstatico
                ? new ColaCircular<Pedido>(capacidadBuffer)
                : new ColaEnlazada<Pedido>();
            var sistema = new SistemaLogistico(ruteo, GeneradorDatos.CrearFlota(), buffer, GeneradorDatos.IdAlmacenCentral);
            foreach (var c in GeneradorDatos.CrearClientes()) sistema.RegistrarCliente(c);
            return sistema;
        }

        // ============================== CLIENTES ==============================

        public void RegistrarCliente(Cliente cliente)
        {
            _clientes.Insertar(cliente.Id, cliente);
            _listaClientes.Agregar(cliente);
        }

        public ArregloDinamico<Cliente> Clientes => _listaClientes;

        public Cliente ObtenerCliente(string id) =>
            _clientes.Buscar(id, out var c) ? c : throw new ArgumentException($"No existe el cliente {id}.");

        // ============================== PEDIDOS ==============================

        /// <summary>
        /// Registra un pedido: genera su guía, lo indexa (hash + ABB) y lo deja en el buffer de recepción.
        /// Si el buffer estático está lleno, primero lo vacía hacia la cola de prioridad.
        /// </summary>
        public Pedido RegistrarPedido(string clienteId, double pesoKg, double largoCm, double anchoCm, double altoCm,
                                      string descripcion, string nodoDestinoId, TipoServicio servicio)
        {
            var cliente = ObtenerCliente(clienteId);
            var destino = Ruteo.ObtenerNodo(nodoDestinoId);
            if (destino.Tipo != TipoNodo.Domicilio)
                throw new ArgumentException("El destino de un pedido debe ser un domicilio.", nameof(nodoDestinoId));

            var paquete = new Paquete(_guias.Siguiente(), pesoKg, largoCm, anchoCm, altoCm, descripcion,
                                      destino.CodigoPostal, destino.Id);
            var pedido = new Pedido(cliente, paquete, servicio, _reloj());

            if (Despacho.BufferLleno) Despacho.ProcesarBuffer(); // evita el desbordamiento del buffer estático
            Catalogo.Registrar(pedido);
            Despacho.RecibirPedido(pedido);

            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.RegistroPedido, pedido.Id,
                $"Alta de pedido {servicio} para {cliente.Nombre}",
                () =>
                {
                    Catalogo.Eliminar(pedido.Id);
                    pedido.RestaurarEstado(EstadoPedido.Cancelado, null); // queda como entrada obsoleta y se descarta sola
                }));
            return pedido;
        }

        /// <summary>Genera pedidos aleatorios reproducibles (para la demostración y las pruebas de estrés).</summary>
        public ArregloDinamico<Pedido> GenerarPedidosAleatorios(int cantidad, int semilla)
        {
            var rnd = new Random(semilla);
            var destinos = GeneradorDatos.DomiciliosConAcceso(Ruteo.Nodos());
            var creados = new ArregloDinamico<Pedido>(Math.Max(1, cantidad));
            for (int i = 0; i < cantidad; i++)
            {
                var d = GeneradorDatos.DatosPaqueteAleatorio(rnd);
                var cliente = _listaClientes[rnd.Next(_listaClientes.Cantidad)];
                var destino = destinos[rnd.Next(destinos.Cantidad)];
                var servicio = rnd.NextDouble() < 0.3 ? TipoServicio.Express : TipoServicio.Estandar;
                creados.Agregar(RegistrarPedido(cliente.Id, d.peso, d.largo, d.ancho, d.alto, d.descripcion, destino.Id, servicio));
            }
            return creados;
        }

        public bool BuscarPedido(string guia, out Pedido pedido) => Catalogo.BuscarPorGuia(guia, out pedido);

        // ============================== ALMACÉN Y DESPACHO ==============================

        /// <summary>Mueve todo el buffer de recepción a la cola de prioridad del almacén.</summary>
        public int ProcesarRecepcion() => Despacho.ProcesarBuffer();

        /// <summary>Asigna pedidos a vehículos respetando la prioridad. Cada asignación se puede deshacer.</summary>
        public ArregloDinamico<Asignacion> AsignarCarga(int maximo, out int sinCapacidad)
        {
            var asignaciones = AsignacionCarga.AsignarPendientes(maximo, out sinCapacidad);
            foreach (var a in asignaciones)
            {
                var pedido = a.Pedido;
                var vehiculo = a.Vehiculo;
                Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.AsignacionVehiculo, pedido.Id,
                    $"Asignado a {vehiculo.Placa}",
                    () =>
                    {
                        vehiculo.Descargar(pedido);
                        pedido.RestaurarEstado(EstadoPedido.EnAlmacen, null);
                        Despacho.Reingresar(pedido);
                    }));
            }
            return asignaciones;
        }

        /// <summary>
        /// El vehículo sale a ruta: se calcula la ruta de reparto (Dijkstra + vecino más cercano)
        /// y sus pedidos pasan a EnRuta.
        /// </summary>
        public HojaDeRuta DespacharVehiculo(string placa)
        {
            var vehiculo = Flota.Buscar(placa) ?? throw new ArgumentException($"No existe el vehículo {placa}.");
            var porSalir = new ArregloDinamico<Pedido>();
            var destinos = new ArregloDinamico<string>();
            foreach (var p in vehiculo.Pedidos)
            {
                if (p.Estado != EstadoPedido.Asignado) continue;
                porSalir.Agregar(p);
                destinos.Agregar(p.Paquete.NodoDestinoId);
            }
            if (porSalir.EstaVacio) throw new InvalidOperationException($"{placa} no tiene pedidos asignados para salir.");

            var hoja = Ruteo.CalcularRutaReparto(IdAlmacenSalida, destinos, regresarAlOrigen: true);

            // Los pedidos cuyo domicilio no tiene camino (grafo no conexo) se quedan en el vehículo como Asignado.
            var sinCamino = new TablaHash<string, bool>(new FuncionHashFnv1a());
            foreach (var n in hoja.NoAlcanzables) sinCamino.InsertarOActualizar(n.Id, true);
            for (int i = porSalir.Cantidad - 1; i >= 0; i--)
                if (sinCamino.Contiene(porSalir[i].Paquete.NodoDestinoId)) porSalir.EliminarEn(i);
            if (porSalir.EstaVacio)
                throw new InvalidOperationException($"Ningún domicilio asignado a {placa} es alcanzable por la red.");

            foreach (var p in porSalir) p.CambiarEstado(EstadoPedido.EnRuta);
            _rutasActivas.InsertarOActualizar(placa, hoja);

            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.SalidaARuta, placa,
                $"{placa} sale con {porSalir.Cantidad} pedidos ({hoja.DistanciaTotalKm:0.0} km)",
                () =>
                {
                    foreach (var p in porSalir) p.RestaurarEstado(EstadoPedido.Asignado, placa);
                    _rutasActivas.Eliminar(placa);
                }));
            return hoja;
        }

        public bool ObtenerRutaActiva(string placa, out HojaDeRuta hoja) => _rutasActivas.Buscar(placa, out hoja);

        /// <summary>Confirma la entrega de un pedido que va en ruta y libera su peso del vehículo.</summary>
        public void ConfirmarEntrega(string guia)
        {
            var pedido = ObtenerPedido(guia);
            if (pedido.Estado != EstadoPedido.EnRuta)
                throw new InvalidOperationException($"El pedido {guia} no está en ruta (estado: {pedido.Estado}).");
            string placa = pedido.PlacaVehiculo!;
            var vehiculo = Flota.Buscar(placa)!;
            vehiculo.Descargar(pedido);
            pedido.CambiarEstado(EstadoPedido.Entregado);

            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.Entrega, guia, $"Entregado por {placa}",
                () =>
                {
                    pedido.RestaurarEstado(EstadoPedido.EnRuta, placa);
                    vehiculo.RestaurarCarga(pedido);
                }));
        }

        /// <summary>Cancela un pedido que aún no sale a ruta.</summary>
        public void CancelarPedido(string guia)
        {
            var pedido = ObtenerPedido(guia);
            var estadoAnterior = pedido.Estado;
            string? placaAnterior = pedido.PlacaVehiculo;
            if (!Pedido.EsTransicionValida(estadoAnterior, EstadoPedido.Cancelado))
                throw new InvalidOperationException($"No se puede cancelar un pedido en estado {estadoAnterior}.");

            Vehiculo? vehiculo = placaAnterior != null ? Flota.Buscar(placaAnterior) : null;
            vehiculo?.Descargar(pedido);
            pedido.CambiarEstado(EstadoPedido.Cancelado);

            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.Cancelacion, guia,
                $"Cancelado (estaba {estadoAnterior})",
                () =>
                {
                    pedido.RestaurarEstado(estadoAnterior, placaAnterior);
                    if (vehiculo != null) vehiculo.RestaurarCarga(pedido);
                    else Despacho.Reingresar(pedido);
                }));
        }

        /// <summary>Revierte la última operación registrada (LIFO). Devuelve null si no hay nada que deshacer.</summary>
        public RegistroAuditoria? Deshacer() => Auditoria.DeshacerUltima();

        private Pedido ObtenerPedido(string guia) =>
            Catalogo.BuscarPorGuia(guia, out var p) ? p : throw new ArgumentException($"No existe el pedido {guia}.");
    }
}
