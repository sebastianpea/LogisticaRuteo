using System;
using Logistica.Estructuras;

namespace Logistica.Algoritmos
{
    /// <summary>Un renglón de la traza: qué vértice se fijó y qué distancias mejoró (relajó).</summary>
    public sealed class PasoDijkstra
    {
        public int Paso { get; }
        public int VerticeFijado { get; }
        public double DistanciaFijada { get; }

        /// <summary>Aristas relajadas en este paso: (vecino, distancia anterior, distancia nueva).</summary>
        public ArregloDinamico<(int Vecino, double Anterior, double Nueva)> Relajaciones { get; } =
            new ArregloDinamico<(int, double, double)>(4);

        /// <summary>Fotografía del arreglo de distancias al terminar el paso.</summary>
        public double[] Distancias { get; internal set; } = Array.Empty<double>();

        public PasoDijkstra(int paso, int vertice, double distancia)
        {
            Paso = paso;
            VerticeFijado = vertice;
            DistanciaFijada = distancia;
        }
    }

    /// <summary>Resultado de Dijkstra desde un origen: distancias mínimas, predecesores y traza.</summary>
    public sealed class ResultadoDijkstra
    {
        public int Origen { get; }
        public double[] Distancias { get; }
        /// <summary>Predecesores[v] = vértice anterior a v en el camino mínimo (-1 si no hay).</summary>
        public int[] Predecesores { get; }
        public ArregloDinamico<PasoDijkstra> Traza { get; }

        public ResultadoDijkstra(int origen, double[] distancias, int[] predecesores, ArregloDinamico<PasoDijkstra> traza)
        {
            Origen = origen;
            Distancias = distancias;
            Predecesores = predecesores;
            Traza = traza;
        }

        public bool EsAlcanzable(int destino) => !double.IsPositiveInfinity(Distancias[destino]);
    }

    /// <summary>
    /// Algoritmo de Dijkstra (1959) para caminos mínimos desde un origen en grafos con pesos no negativos.
    /// </summary>
    /// <remarks>
    /// <para><b>Idea:</b> se mantiene una cola de prioridad con los vértices por su distancia tentativa.
    /// Se extrae el más cercano, se "fija" (su distancia ya es definitiva) y se relajan sus aristas:
    /// si dist[u] + peso(u,v) &lt; dist[v], se mejora dist[v] y se anota u como predecesor de v.</para>
    /// <para><b>Implementación:</b> usa la <see cref="ColaPrioridad{T}"/> propia (montículo binario) con
    /// "eliminación perezosa": en lugar de disminuir la clave, se vuelve a encolar el vértice con la nueva distancia
    /// y, al extraer una entrada obsoleta, se descarta.</para>
    /// <para><b>Complejidad:</b> O((V + E) log V) en tiempo y O(V + E) en espacio.
    /// Con una matriz y búsqueda lineal del mínimo sería O(V²).</para>
    /// </remarks>
    public static class AlgoritmoDijkstra
    {
        /// <param name="grafo">Red con pesos no negativos.</param>
        /// <param name="origen">Índice del vértice de salida.</param>
        /// <param name="registrarTraza">Si es true, guarda cada paso (útil para mostrar y para el reporte).</param>
        public static ResultadoDijkstra Ejecutar<T>(GrafoPonderado<T> grafo, int origen, bool registrarTraza = true)
        {
            if (grafo == null) throw new ArgumentNullException(nameof(grafo));
            int n = grafo.CantidadVertices;
            if (origen < 0 || origen >= n) throw new ArgumentOutOfRangeException(nameof(origen));

            var distancias = new double[n];
            var predecesores = new int[n];
            var fijado = new bool[n];
            for (int i = 0; i < n; i++)
            {
                distancias[i] = double.PositiveInfinity;
                predecesores[i] = -1;
            }
            distancias[origen] = 0;

            var cola = new ColaPrioridad<(int Vertice, double Distancia)>((a, b) => a.Distancia.CompareTo(b.Distancia));
            cola.Encolar((origen, 0));
            var traza = new ArregloDinamico<PasoDijkstra>();
            int paso = 0;

            while (!cola.EstaVacia)
            {
                var (u, du) = cola.Desencolar();
                if (fijado[u] || du > distancias[u]) continue; // entrada obsoleta (eliminación perezosa)
                fijado[u] = true;

                PasoDijkstra? registro = registrarTraza ? new PasoDijkstra(++paso, u, du) : null;

                foreach (var arista in grafo.Vecinos(u))
                {
                    int v = arista.Destino;
                    if (fijado[v]) continue;
                    double candidata = du + arista.Peso;
                    if (candidata < distancias[v])
                    {
                        registro?.Relajaciones.Agregar((v, distancias[v], candidata));
                        distancias[v] = candidata;
                        predecesores[v] = u;
                        cola.Encolar((v, candidata));
                    }
                }

                if (registro != null)
                {
                    registro.Distancias = (double[])distancias.Clone(); // fotografía para la tabla de traza
                    traza.Agregar(registro);
                }
            }

            return new ResultadoDijkstra(origen, distancias, predecesores, traza);
        }
    }
}
