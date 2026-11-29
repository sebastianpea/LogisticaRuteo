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
            DistanciaKm = Validaciones.Positivo(distanciaKm, nameof(distanciaKm), 1000);
        }
    }

    /// <summary>TDA Vehículo de reparto con capacidad de carga y su lista de pedidos asignados.</summary>
    public class Vehiculo
    {
        public string Placa { get; }
        public string Descripcion { get; }
        public double CapacidadKg { get; }
        public double CargaKg { get; private set; }

        private readonly ArregloDinamico<Pedido> _pedidos = new ArregloDinamico<Pedido>();

        public Vehiculo(string placa, string descripcion, double capacidadKg)
        {
            Placa = Validaciones.Requerido(placa, nameof(placa));
            Descripcion = Validaciones.Requerido(descripcion, nameof(descripcion));
            CapacidadKg = Validaciones.Positivo(capacidadKg, nameof(capacidadKg), 30000);
        }

        public double CapacidadDisponibleKg => CapacidadKg - CargaKg;
        public int CantidadPedidos => _pedidos.Cantidad;
        public double PorcentajeOcupacion => CargaKg / CapacidadKg * 100;
        public ArregloDinamico<Pedido> Pedidos => _pedidos;

        public bool PuedeCargar(Pedido pedido) => pedido.Paquete.PesoKg <= CapacidadDisponibleKg + 1e-9;

        /// <exception cref="InvalidOperationException">Si no cabe o el pedido no está en almacén.</exception>
        public void Cargar(Pedido pedido)
        {
            if (pedido == null) throw new ArgumentNullException(nameof(pedido));
            if (!PuedeCargar(pedido))
                throw new InvalidOperationException($"El pedido {pedido.Id} excede la capacidad disponible de {Placa}.");
            pedido.AsignarVehiculo(Placa); // valida que el pedido esté EnAlmacen
            _pedidos.Agregar(pedido);
            CargaKg += pedido.Paquete.PesoKg;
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
        }

        /// <summary>Quita un pedido del vehículo (por ejemplo, al deshacer una asignación).</summary>
        public bool Descargar(Pedido pedido)
        {
            if (!_pedidos.EliminarPrimero(p => ReferenceEquals(p, pedido))) return false;
            CargaKg -= pedido.Paquete.PesoKg;
            if (CargaKg < 1e-9) CargaKg = 0;
            pedido.LiberarVehiculo();
            return true;
        }

        public override string ToString() =>
            $"{Placa} · {Descripcion} · {CargaKg:0.#}/{CapacidadKg:0} kg ({PorcentajeOcupacion:0}%)";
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
        /// Estrategia "primer ajuste" (first fit): el primer vehículo donde cabe el paquete.
        /// O(m) con m = número de vehículos.
        /// </summary>
        public Vehiculo? BuscarConCapacidad(Pedido pedido)
        {
            int i = _vehiculos.BuscarIndice(v => v.PuedeCargar(pedido));
            return i < 0 ? null : _vehiculos[i];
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

        /// <summary>Tiempo estimado a una velocidad promedio urbana de 30 km/h.</summary>
        public double TiempoEstimadoMin => DistanciaTotalKm / 30.0 * 60.0;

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
