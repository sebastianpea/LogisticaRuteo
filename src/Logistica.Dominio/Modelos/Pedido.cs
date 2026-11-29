using System;

namespace Logistica.Dominio
{
    /// <summary>
    /// TDA Pedido: une a un cliente con un paquete y un tipo de servicio, y controla su ciclo de vida.
    /// </summary>
    public class Pedido
    {
        public string Id => Paquete.NumeroGuia;
        public Cliente Cliente { get; }
        public Paquete Paquete { get; }
        public TipoServicio Servicio { get; }
        public DateTime FechaRegistro { get; }
        public EstadoPedido Estado { get; private set; }

        /// <summary>Placa del vehículo que lo lleva (null si aún no está asignado).</summary>
        public string? PlacaVehiculo { get; private set; }

        public Pedido(Cliente cliente, Paquete paquete, TipoServicio servicio, DateTime fechaRegistro)
        {
            Cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
            Paquete = paquete ?? throw new ArgumentNullException(nameof(paquete));
            Servicio = servicio;
            FechaRegistro = fechaRegistro;
            Estado = EstadoPedido.Recibido;
        }

        public bool EsExpress => Servicio == TipoServicio.Express;

        /// <summary>
        /// Cambia el estado validando las transiciones permitidas:
        /// Recibido → EnAlmacen → Asignado → EnRuta → Entregado; se puede cancelar antes de salir a ruta.
        /// </summary>
        /// <exception cref="InvalidOperationException">Si la transición no está permitida.</exception>
        public void CambiarEstado(EstadoPedido nuevo)
        {
            if (!EsTransicionValida(Estado, nuevo))
                throw new InvalidOperationException($"El pedido {Id} no puede pasar de {Estado} a {nuevo}.");
            Estado = nuevo;
        }

        public static bool EsTransicionValida(EstadoPedido actual, EstadoPedido nuevo) => (actual, nuevo) switch
        {
            (EstadoPedido.Recibido, EstadoPedido.EnAlmacen) => true,
            (EstadoPedido.EnAlmacen, EstadoPedido.Asignado) => true,
            (EstadoPedido.Asignado, EstadoPedido.EnRuta) => true,
            (EstadoPedido.EnRuta, EstadoPedido.Entregado) => true,
            (EstadoPedido.Recibido or EstadoPedido.EnAlmacen or EstadoPedido.Asignado, EstadoPedido.Cancelado) => true,
            _ => false
        };

        /// <summary>
        /// Regresa el pedido a un estado anterior SIN validar la transición.
        /// Solo debe usarlo el módulo de auditoría al deshacer una operación registrada en la pila.
        /// </summary>
        public void RestaurarEstado(EstadoPedido anterior, string? placaAnterior)
        {
            Estado = anterior;
            PlacaVehiculo = placaAnterior;
        }

        internal void AsignarVehiculo(string placa)
        {
            CambiarEstado(EstadoPedido.Asignado);
            PlacaVehiculo = placa;
        }

        internal void LiberarVehiculo()
        {
            PlacaVehiculo = null;
        }

        /// <summary>
        /// Criterio de la cola de prioridad: primero Express, después por antigüedad (el más viejo primero).
        /// Negativo = a sale antes que b.
        /// </summary>
        public static int CompararPorPrioridad(Pedido a, Pedido b)
        {
            int c = a.Servicio.CompareTo(b.Servicio); // Express (0) antes que Estándar (1)
            return c != 0 ? c : a.FechaRegistro.CompareTo(b.FechaRegistro);
        }

        public override string ToString() => $"{Id} [{Servicio}] {Estado} · {Paquete.PesoKg:0.##} kg";
    }
}
