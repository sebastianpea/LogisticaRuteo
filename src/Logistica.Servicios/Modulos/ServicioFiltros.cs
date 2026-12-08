using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Filtros de paquetes por origen, destino y ruta. Se usan al cargar un camión ("¿qué paquetes subo para ir
    /// de A a B?") y al ordenar lotes conforme a los envíos.
    /// </summary>
    /// <remarks>
    /// Un paquete "va por la ruta A→B" cuando sale de A y su destino es un punto intermedio o el punto final del
    /// camino mínimo calculado con Dijkstra. Las pertenencias se consultan en una <see cref="TablaHash{TClave,TValor}"/>
    /// propia, O(1) por paquete.
    /// </remarks>
    public static class ServicioFiltros
    {
        public static Predicate<Pedido> PorOrigen(string origenId) => p => p.Paquete.OrigenId == origenId;

        public static Predicate<Pedido> PorDestino(string destinoId) => p => p.Paquete.NodoDestinoId == destinoId;

        /// <summary>Paquetes que salen de <paramref name="origenId"/> y cuyo destino está sobre el camino mínimo hasta <paramref name="destinoId"/>.</summary>
        public static Predicate<Pedido> PorRuta(ServicioRuteo ruteo, string origenId, string destinoId)
        {
            var nodos = ruteo.NodosDeRuta(origenId, destinoId);
            var enRuta = new TablaHash<string, bool>(new FuncionHashFnv1a());
            foreach (var id in nodos) enRuta.InsertarOActualizar(id, true);
            return p => p.Paquete.OrigenId == origenId && enRuta.Contiene(p.Paquete.NodoDestinoId);
        }

        /// <summary>Aplica un filtro a un lote y devuelve una copia con los que lo cumplen.</summary>
        public static Pedido[] Filtrar(Pedido[] lote, Predicate<Pedido> filtro)
        {
            if (lote == null) throw new ArgumentNullException(nameof(lote));
            if (filtro == null) throw new ArgumentNullException(nameof(filtro));
            var salida = new ArregloDinamico<Pedido>(Math.Max(1, lote.Length / 4));
            foreach (var p in lote) if (filtro(p)) salida.Agregar(p);
            return salida.ACopiaArreglo();
        }

        /// <summary>
        /// Comparador que ordena paquetes según el orden de visita de la ruta origen→destino: primero los que se
        /// entregan en la primera parada, y así hasta el destino final. A igual parada, el más pesado primero.
        /// Los paquetes fuera de la ruta quedan al final.
        /// </summary>
        public static Comparison<Pedido> OrdenDeRuta(ServicioRuteo ruteo, string origenId, string destinoId)
        {
            var nodos = ruteo.NodosDeRuta(origenId, destinoId);
            var posicion = new TablaHash<string, int>(new FuncionHashFnv1a());
            for (int i = 0; i < nodos.Cantidad; i++) posicion.InsertarOActualizar(nodos[i], i);
            int Pos(Pedido p) => posicion.Buscar(p.Paquete.NodoDestinoId, out int i) ? i : int.MaxValue;
            return (a, b) =>
            {
                int c = Pos(a).CompareTo(Pos(b));
                return c != 0 ? c : b.Paquete.PesoKg.CompareTo(a.Paquete.PesoKg);
            };
        }
    }
}
