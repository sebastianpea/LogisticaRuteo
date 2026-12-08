using System;
using System.Collections.Generic;
using Logistica.Algoritmos;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Red logística y cálculo de rutas (Fase 5). Construye el grafo ponderado a partir de los nodos y
    /// conexiones viales, ejecuta Dijkstra y arma la hoja de ruta del transportista.
    /// </summary>
    public class ServicioRuteo : ICalculadorRutas
    {
        private readonly GrafoPonderado<NodoDistribucion> _grafo = new GrafoPonderado<NodoDistribucion>(esDirigido: false);
        private readonly ArregloDinamico<ConexionVial> _conexiones = new ArregloDinamico<ConexionVial>();

        public GrafoPonderado<NodoDistribucion> Grafo => _grafo;
        public ArregloDinamico<ConexionVial> Conexiones => _conexiones;

        /// <summary>Último resultado de Dijkstra calculado (para mostrar su traza en pantalla).</summary>
        public ResultadoDijkstra? UltimoResultado { get; private set; }

        public ServicioRuteo(IEnumerable<NodoDistribucion> nodos, IEnumerable<ConexionVial> conexiones)
        {
            foreach (var nodo in nodos) _grafo.AgregarVertice(nodo.Id, nodo);
            foreach (var c in conexiones) AgregarConexion(c);
        }

        /// <exception cref="InvalidOperationException">Si ya existe un tramo entre esos dos nodos.</exception>
        public void AgregarConexion(ConexionVial conexion)
        {
            if (ExisteConexion(conexion.OrigenId, conexion.DestinoId))
                throw new InvalidOperationException($"Ya existe un tramo entre {conexion.OrigenId} y {conexion.DestinoId}.");
            _grafo.AgregarArista(conexion.OrigenId, conexion.DestinoId, conexion.DistanciaKm);
            _conexiones.Agregar(conexion);
            UltimoResultado = null; // las distancias calculadas antes ya no son confiables
        }

        public bool ExisteConexion(string idA, string idB) =>
            _grafo.ExisteVertice(idA) && _grafo.ExisteVertice(idB)
            && _grafo.ExisteArista(_grafo.ObtenerIndice(idA), _grafo.ObtenerIndice(idB));

        /// <summary>Distancia actual del tramo entre dos nodos (+∞ si no hay tramo).</summary>
        public double DistanciaTramo(string idA, string idB) =>
            _grafo.PesoEntre(_grafo.ObtenerIndice(idA), _grafo.ObtenerIndice(idB));

        /// <summary>Cambia los kilómetros de un tramo existente.</summary>
        /// <exception cref="InvalidOperationException">Si no hay tramo entre los nodos.</exception>
        public void ActualizarDistancia(string idA, string idB, double distanciaKm)
        {
            var nueva = new ConexionVial(idA, idB, distanciaKm); // valida el rango
            if (!_grafo.ActualizarPeso(_grafo.ObtenerIndice(idA), _grafo.ObtenerIndice(idB), nueva.DistanciaKm))
                throw new InvalidOperationException($"No existe un tramo entre {idA} y {idB}.");
            _conexiones.EliminarPrimero(c => (c.OrigenId == idA && c.DestinoId == idB) || (c.OrigenId == idB && c.DestinoId == idA));
            _conexiones.Agregar(nueva);
            UltimoResultado = null;
        }

        // ---------------- alta y baja de nodos ----------------

        /// <summary>Da de alta un nodo (almacén, centro de acopio o domicilio). Nace aislado hasta que se le agregue un tramo.</summary>
        /// <exception cref="ClaveDuplicadaException">Si ya existe un nodo con ese Id.</exception>
        public void AgregarNodo(NodoDistribucion nodo)
        {
            if (nodo == null) throw new ArgumentNullException(nameof(nodo));
            _grafo.AgregarVertice(nodo.Id, nodo);
            UltimoResultado = null;
        }

        /// <summary>
        /// Da de baja un nodo con todos sus tramos. Devuelve los tramos que tenía, por si se quiere deshacer.
        /// Las reglas de negocio (no quitar un destino con pedidos activos) las valida <see cref="SistemaLogistico"/>.
        /// </summary>
        public ArregloDinamico<ConexionVial> EliminarNodo(string id)
        {
            var tramos = new ArregloDinamico<ConexionVial>();
            foreach (var c in _conexiones)
                if (c.OrigenId == id || c.DestinoId == id) tramos.Agregar(c);

            _grafo.EliminarVertice(id);
            for (int i = _conexiones.Cantidad - 1; i >= 0; i--)
                if (_conexiones[i].OrigenId == id || _conexiones[i].DestinoId == id) _conexiones.EliminarEn(i);
            UltimoResultado = null;
            return tramos;
        }

        public bool ExisteNodo(string id) => _grafo.ExisteVertice(id);

        /// <summary>Número de islas de la red (componentes conexas).</summary>
        public int ContarIslas() => _grafo.ContarComponentesConexas();

        /// <summary>Nodos agrupados por isla, para proponer qué vértices unir.</summary>
        public ArregloDinamico<ArregloDinamico<NodoDistribucion>> Islas()
        {
            var etiquetas = _grafo.EtiquetarComponentes(out int cantidad);
            var islas = new ArregloDinamico<ArregloDinamico<NodoDistribucion>>(Math.Max(1, cantidad));
            for (int i = 0; i < cantidad; i++) islas.Agregar(new ArregloDinamico<NodoDistribucion>());
            for (int v = 0; v < etiquetas.Length; v++) islas[etiquetas[v]].Agregar(_grafo.ObtenerDato(v));
            return islas;
        }

        /// <summary>
        /// Ids de los nodos del camino mínimo origen→destino (incluye ambos extremos), en orden de recorrido.
        /// Vacío si no hay camino. Sirve para filtrar paquetes "que van por esta ruta".
        /// </summary>
        public ArregloDinamico<string> NodosDeRuta(string origenId, string destinoId)
        {
            var hoja = CalcularRuta(origenId, destinoId);
            var ids = new ArregloDinamico<string>();
            if (!hoja.EsAlcanzable) return ids;
            foreach (var p in hoja.Paradas) ids.Agregar(p.Id);
            return ids;
        }

        /// <summary>Simula el cierre de un tramo (obras, accidente). Las rutas siguientes lo evitarán.</summary>
        public bool CerrarTramo(string origenId, string destinoId)
        {
            bool ok = _grafo.EliminarArista(_grafo.ObtenerIndice(origenId), _grafo.ObtenerIndice(destinoId));
            if (ok) _conexiones.EliminarPrimero(c =>
                (c.OrigenId == origenId && c.DestinoId == destinoId) || (c.OrigenId == destinoId && c.DestinoId == origenId));
            return ok;
        }

        public NodoDistribucion ObtenerNodo(string id) => _grafo.ObtenerDato(_grafo.ObtenerIndice(id));

        public ArregloDinamico<NodoDistribucion> Nodos()
        {
            var nodos = new ArregloDinamico<NodoDistribucion>(Math.Max(1, _grafo.CantidadVertices));
            for (int i = 0; i < _grafo.CantidadVertices; i++) nodos.Agregar(_grafo.ObtenerDato(i));
            return nodos;
        }

        /// <summary>
        /// El domicilio alcanzable más lejano desde un origen (por distancia mínima): el cliente con el peor tiempo
        /// de entrega. Devuelve null si ningún domicilio es alcanzable.
        /// </summary>
        public NodoDistribucion? DomicilioMasLejano(string origenId)
        {
            var resultado = AlgoritmoDijkstra.Ejecutar(_grafo, _grafo.ObtenerIndice(origenId), registrarTraza: false);
            int mejor = -1;
            for (int i = 0; i < _grafo.CantidadVertices; i++)
            {
                if (double.IsPositiveInfinity(resultado.Distancias[i])) continue;    // no hay camino
                if (_grafo.ObtenerDato(i).Tipo != TipoNodo.Domicilio) continue;      // solo clientes
                if (mejor < 0 || resultado.Distancias[i] > resultado.Distancias[mejor]) mejor = i;
            }
            return mejor < 0 ? null : _grafo.ObtenerDato(mejor);
        }

        /// <summary>Ejecuta Dijkstra desde un origen (con traza) sin armar hoja de ruta.</summary>
        public ResultadoDijkstra EjecutarDijkstra(string origenId)
        {
            UltimoResultado = AlgoritmoDijkstra.Ejecutar(_grafo, _grafo.ObtenerIndice(origenId));
            return UltimoResultado;
        }

        public HojaDeRuta CalcularRuta(string origenId, string destinoId)
        {
            var resultado = EjecutarDijkstra(origenId);
            int destino = _grafo.ObtenerIndice(destinoId);
            var origenNodo = ObtenerNodo(origenId);
            var destinoNodo = ObtenerNodo(destinoId);

            var camino = ReconstruccionRuta.Reconstruir(resultado, destino);
            var entregas = new ArregloDinamico<NodoDistribucion>();
            var noAlcanzables = new ArregloDinamico<NodoDistribucion>();
            if (camino.EstaVacio)
            {
                noAlcanzables.Agregar(destinoNodo);
                return new HojaDeRuta(origenNodo, destinoNodo, false, new ArregloDinamico<NodoDistribucion>(),
                                      new ArregloDinamico<TramoRuta>(), double.PositiveInfinity, entregas, noAlcanzables);
            }

            entregas.Agregar(destinoNodo);
            var paradas = new ArregloDinamico<NodoDistribucion>();
            var tramos = new ArregloDinamico<TramoRuta>();
            double total = AgregarCamino(camino, paradas, tramos, 0);
            return new HojaDeRuta(origenNodo, destinoNodo, true, paradas, tramos, total, entregas, noAlcanzables);
        }

        /// <summary>
        /// Ruta de reparto con varias entregas usando la heurística del VECINO MÁS CERCANO:
        /// desde la posición actual se ejecuta Dijkstra y se va al domicilio pendiente más cercano; se repite.
        /// </summary>
        /// <remarks>
        /// Encontrar el orden óptimo de visita es el Problema del Viajero (NP-difícil); el vecino más cercano
        /// da una buena solución en O(k·(V + E) log V) para k entregas. Los destinos sin camino se reportan aparte.
        /// </remarks>
        public HojaDeRuta CalcularRutaReparto(string origenId, ArregloDinamico<string> destinosIds, bool regresarAlOrigen)
        {
            if (destinosIds == null) throw new ArgumentNullException(nameof(destinosIds));
            var origenNodo = ObtenerNodo(origenId);
            int actual = _grafo.ObtenerIndice(origenId);

            // Destinos únicos pendientes (varios paquetes pueden ir al mismo domicilio).
            var pendientes = new ArregloDinamico<int>();
            var vistos = new TablaHash<string, bool>(new FuncionHashFnv1a());
            foreach (var id in destinosIds)
            {
                if (id == origenId || vistos.Contiene(id)) continue;
                vistos.Insertar(id, true);
                pendientes.Agregar(_grafo.ObtenerIndice(id));
            }

            var paradas = new ArregloDinamico<NodoDistribucion>();
            var tramos = new ArregloDinamico<TramoRuta>();
            var entregas = new ArregloDinamico<NodoDistribucion>();
            var noAlcanzables = new ArregloDinamico<NodoDistribucion>();
            paradas.Agregar(origenNodo);
            double total = 0;

            while (!pendientes.EstaVacio)
            {
                var resultado = AlgoritmoDijkstra.Ejecutar(_grafo, actual, registrarTraza: false);

                int mejorPos = -1;
                for (int i = 0; i < pendientes.Cantidad; i++)
                {
                    double d = resultado.Distancias[pendientes[i]];
                    if (double.IsPositiveInfinity(d)) continue;
                    if (mejorPos < 0 || d < resultado.Distancias[pendientes[mejorPos]]) mejorPos = i;
                }

                if (mejorPos < 0) // los que quedan no tienen camino
                {
                    foreach (int v in pendientes) noAlcanzables.Agregar(_grafo.ObtenerDato(v));
                    break;
                }

                int siguiente = pendientes[mejorPos];
                pendientes.EliminarEn(mejorPos);
                var camino = ReconstruccionRuta.Reconstruir(resultado, siguiente);
                total = AgregarCamino(camino, paradas, tramos, total, omitirPrimero: true);
                entregas.Agregar(_grafo.ObtenerDato(siguiente));
                actual = siguiente;
            }

            if (regresarAlOrigen && actual != _grafo.ObtenerIndice(origenId))
            {
                var regreso = AlgoritmoDijkstra.Ejecutar(_grafo, actual, registrarTraza: false);
                var camino = ReconstruccionRuta.Reconstruir(regreso, _grafo.ObtenerIndice(origenId));
                total = AgregarCamino(camino, paradas, tramos, total, omitirPrimero: true);
            }

            var destinoFinal = paradas[paradas.Cantidad - 1];
            return new HojaDeRuta(origenNodo, destinoFinal, noAlcanzables.EstaVacio, paradas, tramos, total, entregas, noAlcanzables);
        }

        /// <summary>Agrega los vértices del camino como paradas y tramos. Devuelve la distancia acumulada.</summary>
        private double AgregarCamino(ArregloDinamico<int> camino, ArregloDinamico<NodoDistribucion> paradas,
                                     ArregloDinamico<TramoRuta> tramos, double acumulado, bool omitirPrimero = false)
        {
            if (!omitirPrimero && camino.Cantidad > 0) paradas.Agregar(_grafo.ObtenerDato(camino[0]));
            for (int i = 1; i < camino.Cantidad; i++)
            {
                double d = _grafo.PesoEntre(camino[i - 1], camino[i]);
                acumulado += d;
                var desde = _grafo.ObtenerDato(camino[i - 1]);
                var hasta = _grafo.ObtenerDato(camino[i]);
                tramos.Agregar(new TramoRuta(desde, hasta, d, acumulado));
                paradas.Agregar(hasta);
            }
            return acumulado;
        }
    }
}
