using System;
using Logistica.Estructuras;

namespace Logistica.Dominio
{
    /// <summary>TDA Nodo de distribución: un vértice de la red (almacén, centro de acopio o domicilio).</summary>
    public class NodoDistribucion
    {
        public string Id { get; }
        public string Nombre { get; }
        public TipoNodo Tipo { get; }
        public string CodigoPostal { get; }

        /// <summary>Coordenadas en un plano de 0 a 1000 para dibujar la red en pantalla.</summary>
        public double X { get; }
        public double Y { get; }

        public NodoDistribucion(string id, string nombre, TipoNodo tipo, string codigoPostal, double x, double y)
        {
            Id = Validaciones.Requerido(id, nameof(id));
            Nombre = Validaciones.Requerido(nombre, nameof(nombre));
            Tipo = tipo;
            CodigoPostal = Validaciones.CodigoPostal(codigoPostal);
            X = x;
            Y = y;
        }

        public bool EsAlmacen => Tipo == TipoNodo.AlmacenCentral;

        public override string ToString() => $"{Nombre} ({Id})";
    }

    /// <summary>TDA Conexión vial: una arista de la red con su distancia en kilómetros.</summary>
    public class ConexionVial
    {
        public string OrigenId { get; }
        public string DestinoId { get; }
        public double DistanciaKm { get; }

        public ConexionVial(string origenId, string destinoId, double distanciaKm)
        {
            OrigenId = Validaciones.Requerido(origenId, nameof(origenId));
            DestinoId = Validaciones.Requerido(destinoId, nameof(destinoId));
            if (origenId == destinoId) throw new ArgumentException("Una conexión no puede unir un nodo consigo mismo.");
            DistanciaKm = Validaciones.Positivo(distanciaKm, nameof(distanciaKm), ConfiguracionSistema.Actual.DistanciaMaximaTramoKm);
        }
    }

    /// <summary>
    /// TDA Vehículo de reparto: capacidad de peso y de volumen, lista de pedidos asignados, estado operativo y ubicación.
    /// </summary>
    /// <remarks>
    /// Un vehículo siempre sabe dónde está (<see cref="UbicacionId"/>) y en qué estado se encuentra
    /// (<see cref="Estado"/>). Solo un vehículo <see cref="EstadoVehiculo.Disponible"/> puede cargar pedidos, y solo
    /// pedidos que salgan del almacén donde está estacionado.
    /// </remarks>
    public class Vehiculo
    {
        public string Placa { get; }
        public string Descripcion { get; }
        public double CapacidadKg { get; }
        public double CapacidadVolumenCm3 { get; }
        public double CargaKg { get; private set; }
        public double VolumenCargadoCm3 { get; private set; }

        public EstadoVehiculo Estado { get; private set; } = EstadoVehiculo.Disponible;

        /// <summary>
        /// Nodo donde está estacionado (almacén). Cuando va en ruta conserva el almacén de salida y
        /// regresa a él al terminar. Vacío = sin ubicación asignada (sin restricción de origen).
        /// </summary>
        public string UbicacionId { get; private set; }

        /// <summary>
        /// Nodo de la red donde está el vehículo en este momento. Estacionado coincide con <see cref="UbicacionId"/>;
        /// en ruta avanza nodo por nodo (ver SistemaLogistico.AvanzarVehiculo).
        /// </summary>
        public string NodoActualId { get; private set; }

        /// <summary>true cuando el vehículo, yendo en ruta, llegó a un almacén a recargar y puede subir más pedidos.</summary>
        public bool EnRecarga { get; private set; }

        /// <summary>Nodo donde se pueden cargar pedidos ahora: el almacén de recarga o, estacionado, su almacén base.</summary>
        public string NodoDeCarga => EnRecarga ? NodoActualId : UbicacionId;

        private readonly ArregloDinamico<Pedido> _pedidos = new ArregloDinamico<Pedido>();

        /// <param name="capacidadVolumenCm3">0 = se calcula como capacidadKg × divisor volumétrico (relación estándar kg/cm³).</param>
        public Vehiculo(string placa, string descripcion, double capacidadKg, string? ubicacionId = null, double capacidadVolumenCm3 = 0)
        {
            var cfg = ConfiguracionSistema.Actual;
            Placa = Validaciones.Requerido(placa, nameof(placa));
            Descripcion = Validaciones.Requerido(descripcion, nameof(descripcion));
            CapacidadKg = Validaciones.Positivo(capacidadKg, nameof(capacidadKg), cfg.CapacidadMaximaVehiculoKg);
            CapacidadVolumenCm3 = capacidadVolumenCm3 > 0
                ? Validaciones.Positivo(capacidadVolumenCm3, nameof(capacidadVolumenCm3))
                : capacidadKg * cfg.DivisorVolumetrico;
            UbicacionId = ubicacionId?.Trim() ?? "";
            NodoActualId = UbicacionId;
        }

        public double CapacidadDisponibleKg => CapacidadKg - CargaKg;
        public double CapacidadDisponibleVolumenCm3 => CapacidadVolumenCm3 - VolumenCargadoCm3;
        public int CantidadPedidos => _pedidos.Cantidad;
        public double PorcentajeOcupacionPeso => CargaKg / CapacidadKg * 100;
        public double PorcentajeOcupacionVolumen => VolumenCargadoCm3 / CapacidadVolumenCm3 * 100;

        /// <summary>Ocupación efectiva: la mayor entre peso y volumen (lo que se llene primero limita al vehículo).</summary>
        public double PorcentajeOcupacion => Math.Max(PorcentajeOcupacionPeso, PorcentajeOcupacionVolumen);

        public ArregloDinamico<Pedido> Pedidos => _pedidos;
        public bool EstaDisponible => Estado == EstadoVehiculo.Disponible;

        /// <summary>Texto para mostrar dónde está el vehículo.</summary>
        public string UbicacionDescripcion => Estado switch
        {
            EstadoVehiculo.EnRuta => string.IsNullOrEmpty(UbicacionId) ? "En ruta" : $"En ruta (salió de {UbicacionId})",
            EstadoVehiculo.EnReparacion => string.IsNullOrEmpty(UbicacionId) ? "En taller" : $"En taller ({UbicacionId})",
            _ => string.IsNullOrEmpty(UbicacionId) ? "Sin ubicación" : UbicacionId
        };

        /// <summary>
        /// true si el vehículo está disponible, el pedido sale del almacén donde está estacionado
        /// y le caben su peso y su volumen.
        /// </summary>
        public bool PuedeCargar(Pedido pedido)
        {
            if (Estado != EstadoVehiculo.Disponible && !EnRecarga) return false;
            if (NodoDeCarga.Length > 0 && pedido.Paquete.OrigenId != NodoDeCarga) return false;
            return pedido.Paquete.PesoKg <= CapacidadDisponibleKg + Tolerancia
                && pedido.Paquete.VolumenCm3 <= CapacidadDisponibleVolumenCm3 + Tolerancia;
        }

        /// <exception cref="InvalidOperationException">Si no está disponible, no cabe o el pedido no está en almacén.</exception>
        public void Cargar(Pedido pedido)
        {
            if (pedido == null) throw new ArgumentNullException(nameof(pedido));
            if (Estado != EstadoVehiculo.Disponible && !EnRecarga)
                throw new InvalidOperationException($"{Placa} no está disponible (estado: {Estado}).");
            if (!PuedeCargar(pedido))
                throw new InvalidOperationException($"El pedido {pedido.Id} no cabe en {Placa} (peso, volumen u origen no compatibles).");
            pedido.AsignarVehiculo(Placa); // valida que el pedido esté EnAlmacen
            _pedidos.Agregar(pedido);
            CargaKg += pedido.Paquete.PesoKg;
            VolumenCargadoCm3 += pedido.Paquete.VolumenCm3;
        }

        /// <summary>
        /// Vuelve a subir un pedido SIN validar su estado. Solo lo usa la auditoría al deshacer
        /// una entrega o una cancelación.
        /// </summary>
        public void RestaurarCarga(Pedido pedido)
        {
            if (pedido == null) throw new ArgumentNullException(nameof(pedido));
            if (_pedidos.BuscarIndice(p => ReferenceEquals(p, pedido)) >= 0) return;
            _pedidos.Agregar(pedido);
            CargaKg += pedido.Paquete.PesoKg;
            VolumenCargadoCm3 += pedido.Paquete.VolumenCm3;
        }

        /// <summary>Quita un pedido del vehículo (por ejemplo, al deshacer una asignación).</summary>
        public bool Descargar(Pedido pedido)
        {
            if (!_pedidos.EliminarPrimero(p => ReferenceEquals(p, pedido))) return false;
            CargaKg -= pedido.Paquete.PesoKg;
            VolumenCargadoCm3 -= pedido.Paquete.VolumenCm3;
            if (CargaKg < Tolerancia) CargaKg = 0;
            if (VolumenCargadoCm3 < Tolerancia) VolumenCargadoCm3 = 0;
            pedido.LiberarVehiculo();
            return true;
        }

        // ---------------- estado operativo ----------------

        /// <summary>El vehículo sale a reparto. Debe estar disponible y llevar al menos un pedido.</summary>
        public void IniciarRuta()
        {
            if (Estado != EstadoVehiculo.Disponible)
                throw new InvalidOperationException($"{Placa} no puede salir: su estado es {Estado}.");
            if (_pedidos.EstaVacio)
                throw new InvalidOperationException($"{Placa} no lleva pedidos: no sale a ruta vacío.");
            Estado = EstadoVehiculo.EnRuta;
            if (UbicacionId.Length > 0) NodoActualId = UbicacionId;
        }

        /// <summary>Mueve el vehículo (en ruta) al siguiente nodo de su recorrido.</summary>
        public void MoverA(string nodoId)
        {
            if (Estado != EstadoVehiculo.EnRuta)
                throw new InvalidOperationException($"{Placa} no está en ruta: no se puede mover (estado: {Estado}).");
            NodoActualId = Validaciones.Requerido(nodoId, nameof(nodoId));
        }

        /// <summary>El vehículo llegó a un almacén durante su ruta y queda listo para recargar.</summary>
        public void IniciarRecarga()
        {
            if (Estado != EstadoVehiculo.EnRuta)
                throw new InvalidOperationException($"{Placa} no está en ruta: no puede recargar.");
            EnRecarga = true;
        }

        public void TerminarRecarga() => EnRecarga = false;

        /// <summary>Restaura posición y recarga SIN validar. Solo para la auditoría al deshacer.</summary>
        public void RestaurarPosicion(string nodoActualId, bool enRecarga)
        {
            NodoActualId = nodoActualId ?? "";
            EnRecarga = enRecarga;
        }

        /// <summary>Termina el reparto: el vehículo queda disponible en el nodo indicado (normalmente su almacén base).</summary>
        public void FinalizarRuta(string nodoId)
        {
            if (Estado != EstadoVehiculo.EnRuta)
                throw new InvalidOperationException($"{Placa} no está en ruta (estado: {Estado}).");
            UbicacionId = Validaciones.Requerido(nodoId, nameof(nodoId));
            NodoActualId = UbicacionId;
            EnRecarga = false;
            Estado = EstadoVehiculo.Disponible;
        }

        /// <summary>Manda el vehículo a reparación. No se puede si lleva pedidos o va en ruta.</summary>
        public void EnviarAReparacion()
        {
            if (Estado == EstadoVehiculo.EnRuta)
                throw new InvalidOperationException($"{Placa} va en ruta: no se puede mandar a reparación.");
            if (!_pedidos.EstaVacio)
                throw new InvalidOperationException($"{Placa} lleva {_pedidos.Cantidad} pedido(s): descárgalos antes de mandarlo a reparación.");
            Estado = EstadoVehiculo.EnReparacion;
        }

        /// <summary>Saca el vehículo del taller y lo deja disponible.</summary>
        public void Habilitar()
        {
            if (Estado != EstadoVehiculo.EnReparacion)
                throw new InvalidOperationException($"{Placa} no está en reparación (estado: {Estado}).");
            Estado = EstadoVehiculo.Disponible;
        }

        /// <summary>Cambia el almacén donde está estacionado. Solo vacío y fuera de ruta.</summary>
        public void Reubicar(string nodoId)
        {
            if (Estado == EstadoVehiculo.EnRuta)
                throw new InvalidOperationException($"{Placa} va en ruta: no se puede reubicar.");
            if (!_pedidos.EstaVacio)
                throw new InvalidOperationException($"{Placa} lleva pedidos de su almacén actual: descárgalos antes de reubicarlo.");
            UbicacionId = Validaciones.Requerido(nodoId, nameof(nodoId));
            NodoActualId = UbicacionId;
        }

        /// <summary>Restaura estado y ubicación SIN validar. Solo para la auditoría al deshacer.</summary>
        public void RestaurarEstado(EstadoVehiculo estado, string ubicacionId)
        {
            Estado = estado;
            UbicacionId = ubicacionId ?? "";
            if (estado != EstadoVehiculo.EnRuta) { NodoActualId = UbicacionId; EnRecarga = false; }
        }

        private const double Tolerancia = 1e-9;

        public override string ToString() =>
            $"{Placa} · {Descripcion} · {CargaKg:0.#}/{CapacidadKg:0} kg ({PorcentajeOcupacion:0}%) · {Estado}";
    }

    /// <summary>Cuántos vehículos hay en un nodo y en qué estado (resumen para "saber cuántos y dónde").</summary>
    public sealed class ResumenFlotaUbicacion
    {
        public string UbicacionId { get; }
        public int Disponibles { get; }
        public int EnRuta { get; }
        public int EnReparacion { get; }
        public int Total => Disponibles + EnRuta + EnReparacion;

        public ResumenFlotaUbicacion(string ubicacionId, int disponibles, int enRuta, int enReparacion)
        {
            UbicacionId = ubicacionId;
            Disponibles = disponibles;
            EnRuta = enRuta;
            EnReparacion = enReparacion;
        }
    }

    /// <summary>Flota de vehículos. Usa el arreglo dinámico propio.</summary>
    public class Flota
    {
        private readonly ArregloDinamico<Vehiculo> _vehiculos = new ArregloDinamico<Vehiculo>();

        public int Cantidad => _vehiculos.Cantidad;
        public ArregloDinamico<Vehiculo> Vehiculos => _vehiculos;

        public void Agregar(Vehiculo vehiculo)
        {
            if (vehiculo == null) throw new ArgumentNullException(nameof(vehiculo));
            if (Buscar(vehiculo.Placa) != null) throw new ClaveDuplicadaException(vehiculo.Placa);
            _vehiculos.Agregar(vehiculo);
        }

        public Vehiculo? Buscar(string placa)
        {
            int i = _vehiculos.BuscarIndice(v => v.Placa == placa);
            return i < 0 ? null : _vehiculos[i];
        }

        /// <summary>
        /// Estrategia "primer ajuste" (first fit): el primer vehículo disponible, estacionado en el almacén del
        /// pedido, donde cabe el paquete. O(m) con m = número de vehículos.
        /// </summary>
        public Vehiculo? BuscarConCapacidad(Pedido pedido)
        {
            int i = _vehiculos.BuscarIndice(v => v.PuedeCargar(pedido));
            return i < 0 ? null : _vehiculos[i];
        }

        /// <summary>Vehículos con ese estado (y, si se indica, estacionados en ese nodo).</summary>
        public ArregloDinamico<Vehiculo> Filtrar(EstadoVehiculo? estado = null, string? ubicacionId = null)
        {
            var salida = new ArregloDinamico<Vehiculo>();
            foreach (var v in _vehiculos)
            {
                if (estado.HasValue && v.Estado != estado.Value) continue;
                if (!string.IsNullOrEmpty(ubicacionId) && v.UbicacionId != ubicacionId) continue;
                salida.Agregar(v);
            }
            return salida;
        }

        /// <summary>Vehículos disponibles para cargar en un almacén (los que van en ruta o están en taller no aparecen).</summary>
        public ArregloDinamico<Vehiculo> DisponiblesEn(string ubicacionId) => Filtrar(EstadoVehiculo.Disponible, ubicacionId);

        /// <summary>Cuántos vehículos hay en cada ubicación, por estado.</summary>
        public ArregloDinamico<ResumenFlotaUbicacion> ResumenPorUbicacion()
        {
            var ubicaciones = new ArregloDinamico<string>();
            foreach (var v in _vehiculos)
                if (ubicaciones.BuscarIndice(u => u == v.UbicacionId) < 0) ubicaciones.Agregar(v.UbicacionId);

            var resumen = new ArregloDinamico<ResumenFlotaUbicacion>();
            foreach (var u in ubicaciones)
            {
                int d = 0, r = 0, t = 0;
                foreach (var v in _vehiculos)
                {
                    if (v.UbicacionId != u) continue;
                    if (v.Estado == EstadoVehiculo.Disponible) d++;
                    else if (v.Estado == EstadoVehiculo.EnRuta) r++;
                    else t++;
                }
                resumen.Agregar(new ResumenFlotaUbicacion(u, d, r, t));
            }
            return resumen;
        }

        public double CapacidadTotalKg()
        {
            double total = 0;
            foreach (var v in _vehiculos) total += v.CapacidadKg;
            return total;
        }
    }

    /// <summary>Un tramo de la hoja de ruta del transportista.</summary>
    public sealed class TramoRuta
    {
        public NodoDistribucion Desde { get; }
        public NodoDistribucion Hasta { get; }
        public double DistanciaKm { get; }
        public double AcumuladoKm { get; }

        public TramoRuta(NodoDistribucion desde, NodoDistribucion hasta, double distanciaKm, double acumuladoKm)
        {
            Desde = desde;
            Hasta = hasta;
            DistanciaKm = distanciaKm;
            AcumuladoKm = acumuladoKm;
        }
    }

    /// <summary>Hoja de ruta: el camino mínimo calculado con Dijkstra, listo para el transportista.</summary>
    public sealed class HojaDeRuta
    {
        public NodoDistribucion Origen { get; }
        public NodoDistribucion Destino { get; }
        public bool EsAlcanzable { get; }
        public ArregloDinamico<NodoDistribucion> Paradas { get; }
        public ArregloDinamico<TramoRuta> Tramos { get; }
        public double DistanciaTotalKm { get; }

        /// <summary>Domicilios donde se entrega (en el orden de visita). En una ruta simple es solo el destino.</summary>
        public ArregloDinamico<NodoDistribucion> PuntosEntrega { get; }

        /// <summary>Destinos a los que no existe camino en la red (grafo no conexo).</summary>
        public ArregloDinamico<NodoDistribucion> NoAlcanzables { get; }

        /// <summary>Tiempo estimado a la velocidad promedio configurada (30 km/h por omisión).</summary>
        public double TiempoEstimadoMin => DistanciaTotalKm / ConfiguracionSistema.Actual.VelocidadPromedioKmH * MinutosPorHora;

        private const double MinutosPorHora = 60.0;

        public HojaDeRuta(NodoDistribucion origen, NodoDistribucion destino, bool esAlcanzable,
                          ArregloDinamico<NodoDistribucion> paradas, ArregloDinamico<TramoRuta> tramos, double distanciaTotalKm,
                          ArregloDinamico<NodoDistribucion>? puntosEntrega = null, ArregloDinamico<NodoDistribucion>? noAlcanzables = null)
        {
            PuntosEntrega = puntosEntrega ?? new ArregloDinamico<NodoDistribucion>();
            NoAlcanzables = noAlcanzables ?? new ArregloDinamico<NodoDistribucion>();
            Origen = origen;
            Destino = destino;
            EsAlcanzable = esAlcanzable;
            Paradas = paradas;
            Tramos = tramos;
            DistanciaTotalKm = distanciaTotalKm;
        }
    }
}
