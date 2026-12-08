namespace Logistica.Dominio
{
    /// <summary>Tipo de servicio contratado. El orden importa: Express (0) tiene más prioridad que Estándar (1).</summary>
    public enum TipoServicio
    {
        Express = 0,
        Estandar = 1
    }

    /// <summary>Ciclo de vida de un pedido.</summary>
    public enum EstadoPedido
    {
        Recibido,     // llegó al buffer de recepción
        EnAlmacen,    // pasó a la cola de despacho priorizado
        Asignado,     // se cargó en un vehículo
        EnRuta,       // el vehículo salió con la hoja de ruta
        Entregado,
        Cancelado
    }

    /// <summary>Estado operativo de un vehículo. Solo los vehículos Disponibles se ofrecen para cargar.</summary>
    public enum EstadoVehiculo
    {
        Disponible,
        EnRuta,
        EnReparacion
    }

    /// <summary>Tipo de punto de la red logística.</summary>
    public enum TipoNodo
    {
        /// <summary>Almacén desde el que salen los vehículos (Centro Norte, Centro Sur, etc.).</summary>
        AlmacenCentral,
        CentroAcopio,
        Domicilio
    }

    /// <summary>Criterios por los que se pueden ordenar lotes de paquetes.</summary>
    public enum CriterioOrden
    {
        Peso,
        CodigoPostal,
        Urgencia
    }
}
