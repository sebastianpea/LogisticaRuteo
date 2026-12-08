using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>Resultado de asignar un pedido: a qué vehículo subió.</summary>
    public readonly struct Asignacion
    {
        public Pedido Pedido { get; }
        public Vehiculo Vehiculo { get; }

        public Asignacion(Pedido pedido, Vehiculo vehiculo)
        {
            Pedido = pedido;
            Vehiculo = vehiculo;
        }
    }

    /// <summary>
    /// Integra la cola de prioridad con la flota (Fase 3, Integrante A): consume los pedidos en orden de prioridad
    /// y los sube al primer vehículo con capacidad suficiente (estrategia first fit).
    /// </summary>
    /// <remarks>
    /// Si un pedido no cabe en ningún vehículo no bloquea a los demás: se aparta y, al terminar,
    /// vuelve a la cola para el siguiente turno. Complejidad O(k·(log n + m)) para k pedidos y m vehículos.
    /// </remarks>
    public class ServicioAsignacionCarga
    {
        private readonly IDespacho _despacho;
        private readonly Flota _flota;

        public ServicioAsignacionCarga(IDespacho despacho, Flota flota)
        {
            _despacho = despacho ?? throw new ArgumentNullException(nameof(despacho));
            _flota = flota ?? throw new ArgumentNullException(nameof(flota));
        }

        /// <param name="maximo">Número máximo de pedidos a asignar en esta llamada.</param>
        /// <param name="sinCapacidad">Pedidos que no cupieron en ningún vehículo (regresan a la cola).</param>
        /// <param name="filtro">Si se indica, solo se cargan los pedidos que lo cumplen (por ejemplo, "su destino está en la ruta A→B").</param>
        /// <param name="vehiculo">Si se indica, todo se carga en ese vehículo; si no, el primero disponible donde quepa.</param>
        public ArregloDinamico<Asignacion> AsignarPendientes(int maximo, out int sinCapacidad,
                                                             Predicate<Pedido>? filtro = null, Vehiculo? vehiculo = null)
        {
            if (maximo < 1) throw new ArgumentOutOfRangeException(nameof(maximo));
            var asignaciones = new ArregloDinamico<Asignacion>();
            var apartados = new ArregloDinamico<Pedido>();
            var excluidos = new ArregloDinamico<Pedido>();

            while (asignaciones.Cantidad < maximo && _despacho.VerSiguiente() != null)
            {
                var pedido = _despacho.TomarSiguiente();
                if (filtro != null && !filtro(pedido))        // no corresponde a esta carga: vuelve a la cola sin contarse
                {
                    excluidos.Agregar(pedido);
                    continue;
                }
                var destino = vehiculo != null ? (vehiculo.PuedeCargar(pedido) ? vehiculo : null) : _flota.BuscarConCapacidad(pedido);
                if (destino == null)
                {
                    apartados.Agregar(pedido);
                    continue;
                }
                destino.Cargar(pedido);
                asignaciones.Agregar(new Asignacion(pedido, destino));
            }

            foreach (var pedido in apartados) _despacho.Reingresar(pedido);
            foreach (var pedido in excluidos) _despacho.Reingresar(pedido);
            sinCapacidad = apartados.Cantidad;
            return asignaciones;
        }
    }
}
