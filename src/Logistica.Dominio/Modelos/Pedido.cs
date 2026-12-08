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
            if (c != 0) return c;
            // A igual servicio, una pieza voluminosa o pesada sale antes: ocupa más bodega y estorba al resto.
            c = b.Paquete.EsCargaEspecial.CompareTo(a.Paquete.EsCargaEspecial);
            return c != 0 ? c : a.FechaRegistro.CompareTo(b.FechaRegistro);
        }

        /// <summary>
        /// Huella del contenido del pedido (sin la guía ni la fecha). Dos pedidos con la misma huella son el mismo
        /// envío capturado dos veces: se usa para eliminar duplicados.
        /// </summary>
        public string FirmaContenido =>
            FirmaDe(Cliente.Id, Paquete.OrigenId, Paquete.NodoDestinoId, Servicio, Paquete.PesoKg, Paquete.LargoCm,
                    Paquete.AnchoCm, Paquete.AltoCm, Paquete.Descripcion);

        /// <summary>Calcula la huella a partir de los datos de captura (antes de crear el pedido, para detectar duplicados).</summary>
        public static string FirmaDe(string clienteId, string origenId, string destinoId, TipoServicio servicio,
                                     double pesoKg, double largoCm, double anchoCm, double altoCm, string descripcion)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return string.Join("|", clienteId, origenId, destinoId, servicio, pesoKg.ToString("R", inv), largoCm.ToString("R", inv),
                               anchoCm.ToString("R", inv), altoCm.ToString("R", inv), Paquete.NormalizarDescripcion(descripcion).ToUpperInvariant());
        }

        /// <summary>true si el pedido ya terminó su ciclo (entregado o cancelado) y no bloquea nuevas capturas iguales.</summary>
        public bool EstaCerrado => Estado == EstadoPedido.Entregado || Estado == EstadoPedido.Cancelado;

        public override string ToString() => $"{Id} [{Servicio}] {Estado} · {Paquete.PesoKg:0.##} kg";
    }
}
