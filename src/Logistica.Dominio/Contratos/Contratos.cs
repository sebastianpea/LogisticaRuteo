using System;
using System.Collections.Generic;
using Logistica.Estructuras;

namespace Logistica.Dominio
{
    /// <summary>Tipos de operación que se registran en la pila de auditoría.</summary>
    public enum TipoOperacion
    {
        RegistroPedido,
        IngresoAlmacen,
        AsignacionVehiculo,
        SalidaARuta,
        Entrega,
        Cancelacion,
        CambioEstadoVehiculo,
        ReubicacionVehiculo,
        AltaNodo,
        BajaNodo,
        AltaTramo,
        BajaTramo,
        CambioPesoTramo,
        MovimientoVehiculo,
        RecargaVehiculo
    }

    /// <summary>Un renglón de la traza transaccional: qué pasó, cuándo y cómo revertirlo.</summary>
    public sealed class RegistroAuditoria
    {
        public DateTime Fecha { get; }
        public TipoOperacion Operacion { get; }
        public string GuiaPedido { get; }
        public string Descripcion { get; }

        /// <summary>Acción que deja el sistema como estaba antes de la operación (patrón Comando).</summary>
        internal Action Revertir { get; }

        public RegistroAuditoria(DateTime fecha, TipoOperacion operacion, string guiaPedido, string descripcion, Action revertir)
        {
            Fecha = fecha;
            Operacion = operacion;
            GuiaPedido = guiaPedido;
            Descripcion = descripcion;
            Revertir = revertir ?? throw new ArgumentNullException(nameof(revertir));
        }

        public void Deshacer() => Revertir();

        public override string ToString() => $"{Fecha:HH:mm:ss} · {Operacion} · {GuiaPedido} · {Descripcion}";
    }

    // ------------------------------------------------------------------------------------
    // Interfaces abstractas de los módulos (Fase 2). La interfaz gráfica y las pruebas dependen
    // de estos contratos y no de las clases concretas (principio de inversión de dependencias).
    // ------------------------------------------------------------------------------------

    /// <summary>Historial de operaciones revertibles (implementado con una Pila).</summary>
    public interface IAuditoria
    {
        int Cantidad { get; }
        void Registrar(RegistroAuditoria registro);
        /// <summary>Revierte la última operación. Devuelve null si no hay nada que deshacer.</summary>
        RegistroAuditoria? DeshacerUltima();
        RegistroAuditoria? VerUltima();
        /// <summary>Del más reciente al más antiguo.</summary>
        IEnumerable<RegistroAuditoria> Historial();
    }

    /// <summary>Catálogo e índice de pedidos por número de guía (Tabla Hash + ABB).</summary>
    public interface ICatalogoPedidos
    {
        int Cantidad { get; }
        void Registrar(Pedido pedido);
        bool BuscarPorGuia(string guia, out Pedido pedido);
        bool Eliminar(string guia);
        /// <summary>Pedidos ordenados por guía (recorrido in-orden del ABB).</summary>
        ArregloDinamico<Pedido> ListarOrdenados();
        ArregloDinamico<Pedido> BuscarRango(string guiaDesde, string guiaHasta);
        /// <summary>Búsqueda secuencial clásica, solo como referencia para comparar eficiencia.</summary>
        bool BuscarSecuencial(string guia, out Pedido pedido);
    }

    /// <summary>Recepción y despacho priorizado (buffer FIFO + Cola de Prioridad).</summary>
    public interface IDespacho
    {
        int EnBuffer { get; }
        int EnAlmacen { get; }
        void RecibirPedido(Pedido pedido);
        /// <summary>Pasa del buffer de recepción a la cola de prioridad. Devuelve cuántos movió.</summary>
        int ProcesarBuffer();
        Pedido? VerSiguiente();
        Pedido TomarSiguiente();
        Pedido[] ColaEnOrdenDeSalida();
        Pedido[] ContenidoBuffer();
        /// <summary>Vuelve a colocar un pedido en el buffer o en la cola según su estado (para deshacer).</summary>
        void Reingresar(Pedido pedido);
    }

    /// <summary>Cálculo de rutas óptimas sobre la red logística (Grafo + Dijkstra).</summary>
    public interface ICalculadorRutas
    {
        HojaDeRuta CalcularRuta(string origenId, string destinoId);
        /// <summary>Ruta con varias entregas: visita siempre el destino pendiente más cercano.</summary>
        HojaDeRuta CalcularRutaReparto(string origenId, ArregloDinamico<string> destinosIds, bool regresarAlOrigen);
    }
}
