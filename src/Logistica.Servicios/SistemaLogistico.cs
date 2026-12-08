using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Fachada del sistema: une catálogo, almacenes (cada uno con su buffer y su cola de prioridad), asignación de carga,
    /// ruteo, flota y auditoría. La interfaz gráfica solo habla con esta clase (patrón Fachada), y cada operación
    /// que cambia el estado del sistema se registra en la pila de auditoría junto con su forma de revertirse.
    /// </summary>
    public class SistemaLogistico
    {
        private readonly GeneradorGuias _guias;
        private readonly Func<DateTime> _reloj;
        private readonly Func<IBufferRecepcion<Pedido>> _fabricaBuffer;
        private readonly TablaHash<string, Cliente> _clientes = new TablaHash<string, Cliente>(new FuncionHashFnv1a());
        private readonly ArregloDinamico<Cliente> _listaClientes = new ArregloDinamico<Cliente>();
        private readonly TablaHash<string, HojaDeRuta> _rutasActivas = new TablaHash<string, HojaDeRuta>(new FuncionHashFnv1a());
        private readonly TablaHash<string, ServicioDespacho> _despachos = new TablaHash<string, ServicioDespacho>(new FuncionHashFnv1a());
        private readonly TablaHash<string, ServicioAsignacionCarga> _asignaciones = new TablaHash<string, ServicioAsignacionCarga>(new FuncionHashFnv1a());
        /// <summary>Huella del contenido → guía del pedido. Detecta capturas repetidas del mismo envío.</summary>
        private readonly TablaHash<string, string> _firmas = new TablaHash<string, string>(new FuncionHashFnv1a());

        public ServicioCatalogo Catalogo { get; }
        public ServicioAuditoria Auditoria { get; }
        public ServicioRuteo Ruteo { get; }
        public Flota Flota { get; }

        /// <summary>Id del almacén predeterminado (donde nacen los pedidos si no se indica otro).</summary>
        public string IdAlmacenSalida { get; }

        /// <summary>Despacho del almacén predeterminado. Para otro almacén usa <see cref="DespachoDe"/>.</summary>
        public ServicioDespacho Despacho => DespachoDe(IdAlmacenSalida);

        /// <summary>Asignación de carga del almacén predeterminado. Para otro almacén usa <see cref="AsignacionDe"/>.</summary>
        public ServicioAsignacionCarga AsignacionCarga => AsignacionDe(IdAlmacenSalida);

        /// <param name="buffer">Buffer de recepción del almacén predeterminado.</param>
        /// <param name="fabricaBuffer">Crea el buffer de cada otro almacén (por omisión, una cola enlazada dinámica).</param>
        public SistemaLogistico(ServicioRuteo ruteo, Flota flota, IBufferRecepcion<Pedido> buffer,
                                string idAlmacenSalida, Func<DateTime>? reloj = null, int consecutivoGuias = 0,
                                Func<IBufferRecepcion<Pedido>>? fabricaBuffer = null)
        {
            Ruteo = ruteo ?? throw new ArgumentNullException(nameof(ruteo));
            Flota = flota ?? throw new ArgumentNullException(nameof(flota));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            Catalogo = new ServicioCatalogo();
            Auditoria = new ServicioAuditoria();
            IdAlmacenSalida = idAlmacenSalida;
            if (!Ruteo.ObtenerNodo(idAlmacenSalida).EsAlmacen) // también valida que exista
                throw new ArgumentException($"El nodo {idAlmacenSalida} no es un almacén.", nameof(idAlmacenSalida));
            _reloj = reloj ?? (() => DateTime.Now);
            _guias = new GeneradorGuias(consecutivoGuias);
            _fabricaBuffer = fabricaBuffer ?? (() => new ColaEnlazada<Pedido>());

            CrearAlmacen(idAlmacenSalida, buffer);
            foreach (var nodo in Ruteo.Nodos())
                if (nodo.EsAlmacen && nodo.Id != idAlmacenSalida) CrearAlmacen(nodo.Id, _fabricaBuffer());
        }

        /// <summary>Crea el sistema con la red, flota y clientes de ejemplo de la empresa ficticia.</summary>
        /// <param name="bufferEstatico">true = cola circular de capacidad fija; false = cola enlazada dinámica.</param>
        /// <param name="capacidadBuffer">0 = usa la capacidad de la configuración.</param>
        public static SistemaLogistico CrearDemo(bool bufferEstatico = true, int capacidadBuffer = 0)
        {
            if (capacidadBuffer <= 0) capacidadBuffer = ConfiguracionSistema.Actual.CapacidadBufferEstatico;
            Func<IBufferRecepcion<Pedido>> fabrica = bufferEstatico
                ? () => new ColaCircular<Pedido>(capacidadBuffer)
                : () => new ColaEnlazada<Pedido>();
            var nodos = GeneradorDatos.CrearNodos();
            var ruteo = new ServicioRuteo(nodos, GeneradorDatos.CrearConexiones(nodos));
            var sistema = new SistemaLogistico(ruteo, GeneradorDatos.CrearFlota(), fabrica(), GeneradorDatos.IdAlmacenNorte,
                                               fabricaBuffer: fabrica);
            foreach (var c in GeneradorDatos.CrearClientes()) sistema.RegistrarCliente(c);
            return sistema;
        }

        // ============================== ALMACENES ==============================

        private void CrearAlmacen(string id, IBufferRecepcion<Pedido> buffer)
        {
            var despacho = new ServicioDespacho(buffer);
            _despachos.InsertarOActualizar(id, despacho);
            _asignaciones.InsertarOActualizar(id, new ServicioAsignacionCarga(despacho, Flota));
        }

        /// <summary>Almacenes de la red (nodos de tipo almacén), en el orden en que se dieron de alta.</summary>
        public ArregloDinamico<NodoDistribucion> Almacenes()
        {
            var salida = new ArregloDinamico<NodoDistribucion>();
            foreach (var n in Ruteo.Nodos()) if (n.EsAlmacen) salida.Agregar(n);
            return salida;
        }

        /// <exception cref="ArgumentException">Si el nodo no es un almacén de este sistema.</exception>
        public ServicioDespacho DespachoDe(string almacenId) =>
            _despachos.Buscar(almacenId ?? "", out var d) ? d : throw new ArgumentException($"{almacenId} no es un almacén del sistema.");

        public ServicioAsignacionCarga AsignacionDe(string almacenId) =>
            _asignaciones.Buscar(almacenId ?? "", out var a) ? a : throw new ArgumentException($"{almacenId} no es un almacén del sistema.");

        public int TotalEnBuffer { get { int n = 0; foreach (var a in Almacenes()) n += DespachoDe(a.Id).EnBuffer; return n; } }
        public int TotalEnAlmacen { get { int n = 0; foreach (var a in Almacenes()) n += DespachoDe(a.Id).EnAlmacen; return n; } }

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
        /// Registra un pedido: genera su guía, lo indexa (hash + ABB) y lo deja en el buffer de recepción de su almacén de origen.
        /// Si el buffer estático está lleno, primero lo vacía hacia la cola de prioridad.
        /// </summary>
        /// <param name="origenId">Almacén desde el que sale; null = el almacén predeterminado.</param>
        /// <exception cref="PedidoDuplicadoException">Si ya hay un pedido activo idéntico (y la configuración lo bloquea).</exception>
        public Pedido RegistrarPedido(string clienteId, double pesoKg, double largoCm, double anchoCm, double altoCm,
                                      string descripcion, string nodoDestinoId, TipoServicio servicio, string? origenId = null)
        {
            var cliente = ObtenerCliente(clienteId);
            var destino = Ruteo.ObtenerNodo(nodoDestinoId);
            if (destino.Tipo != TipoNodo.Domicilio)
                throw new ArgumentException("El destino de un pedido debe ser un domicilio.", nameof(nodoDestinoId));
            string origen = string.IsNullOrWhiteSpace(origenId) ? IdAlmacenSalida : origenId.Trim();
            if (!Ruteo.ObtenerNodo(origen).EsAlmacen)
                throw new ArgumentException($"El origen {origen} no es un almacén.", nameof(origenId));

            // Duplicados: el mismo envío capturado dos veces. Se conserva solo el primero mientras siga activo.
            string firma = Pedido.FirmaDe(cliente.Id, origen, destino.Id, servicio, pesoKg, largoCm, anchoCm, altoCm, descripcion);
            if (ConfiguracionSistema.Actual.BloquearPedidosDuplicados && _firmas.Buscar(firma, out var guiaExistente)
                && Catalogo.BuscarPorGuia(guiaExistente, out var existente) && !existente.EstaCerrado)
                throw new PedidoDuplicadoException(guiaExistente);

            var paquete = new Paquete(_guias.Siguiente(), pesoKg, largoCm, anchoCm, altoCm, descripcion,
                                      destino.CodigoPostal, destino.Id, origen);
            var pedido = new Pedido(cliente, paquete, servicio, _reloj());
            var despacho = DespachoDe(origen);

            if (despacho.BufferLleno) despacho.ProcesarBuffer(); // evita el desbordamiento del buffer estático
            Catalogo.Registrar(pedido);
            despacho.RecibirPedido(pedido);
            _firmas.InsertarOActualizar(firma, pedido.Id);

            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.RegistroPedido, pedido.Id,
                $"Alta de pedido {servicio} para {cliente.Nombre} ({origen} → {destino.Id})",
                () =>
                {
                    Catalogo.Eliminar(pedido.Id);
                    pedido.RestaurarEstado(EstadoPedido.Cancelado, null); // queda como entrada obsoleta y se descarta sola
                    if (_firmas.Buscar(firma, out var g) && g == pedido.Id) _firmas.Eliminar(firma);
                }));
            return pedido;
        }

        /// <summary>Genera pedidos aleatorios reproducibles (para la demostración y las pruebas de estrés).</summary>
        /// <param name="repartirAlmacenes">true = el origen se elige al azar entre los almacenes; false = todos salen del predeterminado.</param>
        public ArregloDinamico<Pedido> GenerarPedidosAleatorios(int cantidad, int semilla, bool repartirAlmacenes = false)
        {
            var rnd = new Random(semilla);
            var destinos = GeneradorDatos.DomiciliosConAcceso(Ruteo.Nodos());
            var almacenes = Almacenes();
            var creados = new ArregloDinamico<Pedido>(Math.Max(1, cantidad));
            int intentos = 0, maxIntentos = Math.Max(10, cantidad * 3);
            while (creados.Cantidad < cantidad && intentos++ < maxIntentos)
            {
                var d = GeneradorDatos.DatosPaqueteAleatorio(rnd);
                var cliente = _listaClientes[rnd.Next(_listaClientes.Cantidad)];
                var destino = destinos[rnd.Next(destinos.Cantidad)];
                var servicio = rnd.NextDouble() < 0.3 ? TipoServicio.Express : TipoServicio.Estandar;
                string origen = repartirAlmacenes ? almacenes[rnd.Next(almacenes.Cantidad)].Id : IdAlmacenSalida;
                try
                {
                    creados.Agregar(RegistrarPedido(cliente.Id, d.peso, d.largo, d.ancho, d.alto, d.descripcion, destino.Id, servicio, origen));
                }
                catch (PedidoDuplicadoException)
                {
                    // Dos capturas idénticas por azar: se descarta la repetida y se genera otra.
                }
            }
            return creados;
        }

        public bool BuscarPedido(string guia, out Pedido pedido) => Catalogo.BuscarPorGuia(guia, out pedido);

        /// <summary>
        /// Revisa el catálogo y cancela los pedidos activos idénticos a otro anterior, dejando solo uno de cada grupo
        /// (el primero registrado). Devuelve las guías canceladas.
        /// </summary>
        public ArregloDinamico<string> DepurarDuplicados()
        {
            var vistos = new TablaHash<string, string>(new FuncionHashFnv1a());
            var canceladas = new ArregloDinamico<string>();
            foreach (var p in Catalogo.TodosEnOrdenDeRegistro())
            {
                if (p.EstaCerrado) continue;
                string firma = p.FirmaContenido;
                if (!vistos.Contiene(firma)) { vistos.Insertar(firma, p.Id); continue; }
                if (!Pedido.EsTransicionValida(p.Estado, EstadoPedido.Cancelado)) continue; // ya va en ruta: no se toca
                CancelarPedido(p.Id);
                canceladas.Agregar(p.Id);
            }
            return canceladas;
        }

        // ============================== ALMACÉN Y DESPACHO ==============================

        /// <summary>Mueve el buffer de recepción a la cola de prioridad. Sin argumento, de todos los almacenes.</summary>
        public int ProcesarRecepcion(string? almacenId = null)
        {
            if (almacenId != null) return DespachoDe(almacenId).ProcesarBuffer();
            int movidos = 0;
            foreach (var a in Almacenes()) movidos += DespachoDe(a.Id).ProcesarBuffer();
            return movidos;
        }

        /// <summary>
        /// Asigna pedidos a vehículos respetando la prioridad. Cada asignación se puede deshacer.
        /// </summary>
        /// <param name="almacenId">Almacén del que se toman los pedidos; null = el del vehículo indicado, o el predeterminado.</param>
        /// <param name="filtro">Solo se cargan los pedidos que lo cumplen (ver <see cref="ServicioFiltros"/>).</param>
        /// <param name="placa">Si se indica, todo se carga en ese vehículo (debe estar disponible); si no, first fit.</param>
        public ArregloDinamico<Asignacion> AsignarCarga(int maximo, out int sinCapacidad, string? almacenId = null,
                                                        Predicate<Pedido>? filtro = null, string? placa = null)
        {
            Vehiculo? vehiculoElegido = null;
            if (!string.IsNullOrEmpty(placa))
            {
                vehiculoElegido = ObtenerVehiculo(placa);
                if (!vehiculoElegido.EstaDisponible)
                    throw new InvalidOperationException($"{placa} no está disponible (estado: {vehiculoElegido.Estado}).");
            }
            string almacen = almacenId ?? (vehiculoElegido != null && vehiculoElegido.UbicacionId.Length > 0
                                           ? vehiculoElegido.UbicacionId : IdAlmacenSalida);
            if (vehiculoElegido != null && vehiculoElegido.UbicacionId.Length > 0 && vehiculoElegido.UbicacionId != almacen)
                throw new InvalidOperationException($"{placa} está en {vehiculoElegido.UbicacionId}, no en {almacen}.");

            var asignaciones = AsignacionDe(almacen).AsignarPendientes(maximo, out sinCapacidad, filtro, vehiculoElegido);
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
                        DespachoDe(pedido.Paquete.OrigenId).Reingresar(pedido);
                    }));
            }
            return asignaciones;
        }

        /// <summary>
        /// El vehículo sale a ruta desde el almacén donde está: se calcula la ruta de reparto (Dijkstra + vecino más cercano),
        /// sus pedidos pasan a EnRuta y el vehículo queda EnRuta (deja de aparecer como disponible).
        /// </summary>
        public HojaDeRuta DespacharVehiculo(string placa)
        {
            var vehiculo = ObtenerVehiculo(placa);
            if (vehiculo.Estado != EstadoVehiculo.Disponible)
                throw new InvalidOperationException($"{placa} no puede salir: su estado es {vehiculo.Estado}.");
            string origenId = vehiculo.UbicacionId.Length > 0 ? vehiculo.UbicacionId : IdAlmacenSalida;

            var porSalir = new ArregloDinamico<Pedido>();
            var destinos = new ArregloDinamico<string>();
            foreach (var p in vehiculo.Pedidos)
            {
                if (p.Estado != EstadoPedido.Asignado) continue;
                porSalir.Agregar(p);
                destinos.Agregar(p.Paquete.NodoDestinoId);
            }
            if (porSalir.EstaVacio) throw new InvalidOperationException($"{placa} no tiene pedidos asignados para salir: no sale vacío.");

            var hoja = Ruteo.CalcularRutaReparto(origenId, destinos, regresarAlOrigen: true);

            // Los pedidos cuyo domicilio no tiene camino (grafo no conexo) se quedan en el vehículo como Asignado.
            var sinCamino = new TablaHash<string, bool>(new FuncionHashFnv1a());
            foreach (var n in hoja.NoAlcanzables) sinCamino.InsertarOActualizar(n.Id, true);
            for (int i = porSalir.Cantidad - 1; i >= 0; i--)
                if (sinCamino.Contiene(porSalir[i].Paquete.NodoDestinoId)) porSalir.EliminarEn(i);
            if (porSalir.EstaVacio)
                throw new InvalidOperationException($"Ningún domicilio asignado a {placa} es alcanzable por la red.");

            foreach (var p in porSalir) p.CambiarEstado(EstadoPedido.EnRuta);
            vehiculo.IniciarRuta();
            _rutasActivas.InsertarOActualizar(placa, hoja);

            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.SalidaARuta, placa,
                $"{placa} sale de {origenId} con {porSalir.Cantidad} pedidos ({hoja.DistanciaTotalKm:0.0} km)",
                () =>
                {
                    foreach (var p in porSalir) p.RestaurarEstado(EstadoPedido.Asignado, placa);
                    vehiculo.RestaurarEstado(EstadoVehiculo.Disponible, origenId);
                    _rutasActivas.Eliminar(placa);
                }));
            return hoja;
        }

        public bool ObtenerRutaActiva(string placa, out HojaDeRuta hoja) => _rutasActivas.Buscar(placa, out hoja);

        /// <summary>
        /// Confirma la entrega de un pedido que va en ruta y libera su peso del vehículo. Cuando se entrega el último
        /// pedido en ruta, el vehículo regresa a su almacén y vuelve a estar disponible.
        /// </summary>
        public void ConfirmarEntrega(string guia)
        {
            var pedido = ObtenerPedido(guia);
            if (pedido.Estado != EstadoPedido.EnRuta)
                throw new InvalidOperationException($"El pedido {guia} no está en ruta (estado: {pedido.Estado}).");
            string placa = pedido.PlacaVehiculo!;
            var vehiculo = Flota.Buscar(placa)!;
            vehiculo.Descargar(pedido);
            pedido.CambiarEstado(EstadoPedido.Entregado);

            // ¿Era el último pedido en ruta? Entonces el camión termina el reparto y regresa a su base.
            bool terminoRuta = vehiculo.Estado == EstadoVehiculo.EnRuta && vehiculo.Pedidos.BuscarIndice(p => p.Estado == EstadoPedido.EnRuta) < 0;
            string baseId = vehiculo.UbicacionId;
            HojaDeRuta? hojaTerminada = null;
            if (terminoRuta)
            {
                if (_rutasActivas.Buscar(placa, out var h)) { hojaTerminada = h; baseId = h.Origen.Id; }
                vehiculo.FinalizarRuta(baseId);
                _rutasActivas.Eliminar(placa);
            }

            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.Entrega, guia,
                terminoRuta ? $"Entregado por {placa}; {placa} regresa a {baseId}" : $"Entregado por {placa}",
                () =>
                {
                    pedido.RestaurarEstado(EstadoPedido.EnRuta, placa);
                    vehiculo.RestaurarCarga(pedido);
                    if (terminoRuta)
                    {
                        vehiculo.RestaurarEstado(EstadoVehiculo.EnRuta, baseId);
                        if (hojaTerminada != null) _rutasActivas.InsertarOActualizar(placa, hojaTerminada);
                    }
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
                    else DespachoDe(pedido.Paquete.OrigenId).Reingresar(pedido);
                }));
        }

        // ============================== FLOTA ==============================

        public Vehiculo ObtenerVehiculo(string placa) =>
            Flota.Buscar(placa ?? "") ?? throw new ArgumentException($"No existe el vehículo {placa}.");

        /// <summary>Cuántos vehículos hay en cada almacén y en qué estado.</summary>
        public ArregloDinamico<ResumenFlotaUbicacion> ResumenFlota() => Flota.ResumenPorUbicacion();

        /// <summary>Manda un vehículo vacío al taller. Deja de aparecer entre los disponibles.</summary>
        public void EnviarAReparacion(string placa)
        {
            var v = ObtenerVehiculo(placa);
            var estadoAntes = v.Estado;
            string ubicacionAntes = v.UbicacionId;
            v.EnviarAReparacion();
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.CambioEstadoVehiculo, placa,
                $"{placa} enviado a reparación", () => v.RestaurarEstado(estadoAntes, ubicacionAntes)));
        }

        /// <summary>Saca un vehículo del taller: vuelve a estar disponible en su almacén.</summary>
        public void HabilitarVehiculo(string placa)
        {
            var v = ObtenerVehiculo(placa);
            var estadoAntes = v.Estado;
            string ubicacionAntes = v.UbicacionId;
            v.Habilitar();
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.CambioEstadoVehiculo, placa,
                $"{placa} sale de reparación y queda disponible", () => v.RestaurarEstado(estadoAntes, ubicacionAntes)));
        }

        /// <summary>Cambia el almacén donde está estacionado un vehículo vacío (por ejemplo, para equilibrar la flota).</summary>
        public void ReubicarVehiculo(string placa, string almacenId)
        {
            var v = ObtenerVehiculo(placa);
            if (!Ruteo.ObtenerNodo(almacenId).EsAlmacen)
                throw new ArgumentException($"{almacenId} no es un almacén.", nameof(almacenId));
            string ubicacionAntes = v.UbicacionId;
            var estadoAntes = v.Estado;
            v.Reubicar(almacenId);
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.ReubicacionVehiculo, placa,
                $"{placa} reubicado de {(ubicacionAntes.Length == 0 ? "sin ubicación" : ubicacionAntes)} a {almacenId}",
                () => v.RestaurarEstado(estadoAntes, ubicacionAntes)));
        }

        // ============================== RED: ALTA Y BAJA DE NODOS Y TRAMOS ==============================

        /// <summary>Da de alta un vértice. Si es un almacén, también se crea su buffer y su cola de despacho.</summary>
        public void AgregarNodo(NodoDistribucion nodo)
        {
            Ruteo.AgregarNodo(nodo);
            if (nodo.EsAlmacen) CrearAlmacen(nodo.Id, _fabricaBuffer());
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.AltaNodo, nodo.Id, $"Alta de nodo {nodo.Nombre} ({nodo.Tipo})",
                () => QuitarNodoSinValidar(nodo.Id)));
        }

        /// <summary>
        /// Da de baja un vértice con sus tramos. No se permite si es el almacén predeterminado, si tiene vehículos estacionados
        /// o si algún pedido activo sale de él o va hacia él.
        /// </summary>
        public void EliminarNodo(string id)
        {
            var nodo = Ruteo.ObtenerNodo(id);
            if (id == IdAlmacenSalida)
                throw new InvalidOperationException("No se puede dar de baja el almacén predeterminado.");
            foreach (var p in Catalogo.TodosEnOrdenDeRegistro())
                if (!p.EstaCerrado && (p.Paquete.NodoDestinoId == id || p.Paquete.OrigenId == id))
                    throw new InvalidOperationException($"No se puede dar de baja {id}: el pedido activo {p.Id} lo usa como origen o destino.");
            foreach (var v in Flota.Vehiculos)
                if (v.UbicacionId == id)
                    throw new InvalidOperationException($"No se puede dar de baja {id}: tiene estacionado el vehículo {v.Placa}. Reubícalo primero.");

            var tramos = QuitarNodoSinValidar(id);
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.BajaNodo, id, $"Baja de nodo {nodo.Nombre} y {tramos.Cantidad} tramo(s)",
                () =>
                {
                    Ruteo.AgregarNodo(nodo);
                    if (nodo.EsAlmacen) CrearAlmacen(nodo.Id, _fabricaBuffer());
                    foreach (var t in tramos) Ruteo.AgregarConexion(t);
                }));
        }

        private ArregloDinamico<ConexionVial> QuitarNodoSinValidar(string id)
        {
            bool eraAlmacen = Ruteo.ObtenerNodo(id).EsAlmacen;
            var tramos = Ruteo.EliminarNodo(id);
            if (eraAlmacen) { _despachos.Eliminar(id); _asignaciones.Eliminar(id); }
            return tramos;
        }

        /// <summary>Une dos nodos cualesquiera (también vértices aislados) con un tramo de la distancia indicada.</summary>
        public void AgregarTramo(string idA, string idB, double distanciaKm)
        {
            Ruteo.ObtenerNodo(idA);
            Ruteo.ObtenerNodo(idB);
            Ruteo.AgregarConexion(new ConexionVial(idA, idB, distanciaKm));
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.AltaTramo, $"{idA}↔{idB}",
                $"Alta de tramo {idA} ↔ {idB} ({distanciaKm:0.0} km)", () => Ruteo.CerrarTramo(idA, idB)));
        }

        /// <summary>Da de baja un tramo. Devuelve false si no existía.</summary>
        public bool EliminarTramo(string idA, string idB)
        {
            if (!Ruteo.ExisteConexion(idA, idB)) return false;
            double km = Ruteo.DistanciaTramo(idA, idB);
            Ruteo.CerrarTramo(idA, idB);
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.BajaTramo, $"{idA}↔{idB}",
                $"Baja de tramo {idA} ↔ {idB} ({km:0.0} km)", () => Ruteo.AgregarConexion(new ConexionVial(idA, idB, km))));
            return true;
        }

        /// <summary>Cambia la distancia de un tramo existente.</summary>
        public void ActualizarTramo(string idA, string idB, double distanciaKm)
        {
            double antes = Ruteo.DistanciaTramo(idA, idB);
            Ruteo.ActualizarDistancia(idA, idB, distanciaKm);
            Auditoria.Registrar(new RegistroAuditoria(_reloj(), TipoOperacion.CambioPesoTramo, $"{idA}↔{idB}",
                $"Tramo {idA} ↔ {idB}: {antes:0.0} km → {distanciaKm:0.0} km", () => Ruteo.ActualizarDistancia(idA, idB, antes)));
        }

        // ============================== AUDITORÍA ==============================

        /// <summary>Revierte la última operación registrada (LIFO). Devuelve null si no hay nada que deshacer.</summary>
        public RegistroAuditoria? Deshacer() => Auditoria.DeshacerUltima();

        /// <summary>
        /// Revierte las últimas <paramref name="cantidad"/> operaciones (de la más reciente hacia atrás).
        /// Una pila solo permite sacar por la cima, así que "deshacer hasta un registro" son varios deshacer seguidos.
        /// </summary>
        public int Deshacer(int cantidad)
        {
            int hechas = 0;
            while (hechas < cantidad && Deshacer() != null) hechas++;
            return hechas;
        }

        private Pedido ObtenerPedido(string guia) =>
            Catalogo.BuscarPorGuia(guia, out var p) ? p : throw new ArgumentException($"No existe el pedido {guia}.");
    }
}
