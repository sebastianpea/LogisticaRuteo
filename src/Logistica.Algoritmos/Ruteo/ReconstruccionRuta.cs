using System;
using Logistica.Estructuras;

namespace Logistica.Algoritmos
{
    /// <summary>
    /// Reconstruye el camino mínimo a partir del arreglo de predecesores que deja Dijkstra.
    /// </summary>
    /// <remarks>
    /// <para><b>Recursión:</b> el camino al destino es "el camino a su predecesor" seguido del destino.</para>
    /// <para>Caso base: el vértice es el origen (no tiene predecesor) → el camino es solo él.</para>
    /// <para>Caso recursivo: Reconstruir(pred[v]) y después agregar v. Como la llamada recursiva se resuelve
    /// antes de agregar v, la ruta sale en orden natural origen → destino sin tener que invertirla.</para>
    /// <para>Complejidad: O(L) en tiempo y O(L) de pila de llamadas, donde L es el número de vértices del camino
    /// (L ≤ V). En una red de reparto L es pequeño, así que no hay riesgo de desbordamiento de pila.</para>
    /// </remarks>
    public static class ReconstruccionRuta
    {
        /// <returns>Índices de los vértices desde el origen hasta el destino, o un arreglo vacío si no es alcanzable.</returns>
        public static ArregloDinamico<int> Reconstruir(ResultadoDijkstra resultado, int destino)
        {
            if (resultado == null) throw new ArgumentNullException(nameof(resultado));
            if (destino < 0 || destino >= resultado.Predecesores.Length)
                throw new ArgumentOutOfRangeException(nameof(destino));

            var camino = new ArregloDinamico<int>();
            if (!resultado.EsAlcanzable(destino)) return camino; // grafo no conexo: no hay ruta
            ReconstruirRecursivo(resultado.Predecesores, resultado.Origen, destino, camino, 0);
            return camino;
        }

        private static void ReconstruirRecursivo(int[] predecesores, int origen, int vertice, ArregloDinamico<int> camino, int profundidad)
        {
            // Protección: un ciclo en los predecesores indicaría datos corruptos; se corta en vez de recursar sin fin.
            if (profundidad > predecesores.Length)
                throw new InvalidOperationException("El arreglo de predecesores contiene un ciclo.");

            if (vertice == origen)          // caso base
            {
                camino.Agregar(vertice);
                return;
            }

            int anterior = predecesores[vertice];
            if (anterior < 0)
                throw new InvalidOperationException($"El vértice {vertice} no tiene predecesor y no es el origen.");

            ReconstruirRecursivo(predecesores, origen, anterior, camino, profundidad + 1); // caso recursivo
            camino.Agregar(vertice);
        }
    }
}
