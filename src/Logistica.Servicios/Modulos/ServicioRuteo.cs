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

        public void AgregarConexion(ConexionVial conexion)
        {
            _grafo.AgregarArista(conexion.OrigenId, conexion.DestinoId, conexion.DistanciaKm);
            _conexiones.Agregar(conexion);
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
        /// EJERCICIO 2 (Sebastián): el domicilio alcanzable más lejano desde un origen (por distancia mínima).
        /// Sirve para saber qué cliente tiene el peor tiempo de entrega. Devuelve null si no hay ninguno alcanzable.
        /// </summary>
        /// <remarks>
        /// TODO Ejercicio 2. Pistas:
        ///  1. Ejecuta AlgoritmoDijkstra.Ejecutar(_grafo, _grafo.ObtenerIndice(origenId), registrarTraza: false).
        ///  2. El resultado trae Distancias[i] para cada vértice i.
        ///  3. Busca el i con la distancia MÁS GRANDE, pero salta los que:
        ///     - tienen distancia infinita (double.IsPositiveInfinity) → no hay camino;
        ///     - no son domicilios (_grafo.ObtenerDato(i).Tipo != TipoNodo.Domicilio).
        ///  4. Devuelve _grafo.ObtenerDato(mejor), o null si nunca encontraste uno.
        /// Pruebas: CP-66 y CP-67. Desde ALM-01 la respuesta correcta es D-11 (13.9 km).
        /// </remarks>
        public NodoDistribucion? DomicilioMasLejano(string origenId)
        {
            // TODO Ejercicio 2: borra esta línea y programa el método
            throw new NotImplementedException("Ejercicio 2 pendiente (ver docs/EJERCICIOS.md)");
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
