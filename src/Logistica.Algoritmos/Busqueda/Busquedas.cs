using System;

namespace Logistica.Algoritmos
{
    /// <summary>Métodos de búsqueda clásicos usados como punto de comparación contra la Tabla Hash y el ABB.</summary>
    public static class Busquedas
    {
        /// <summary>
        /// Búsqueda secuencial: revisa uno por uno. O(n) en el peor caso y en promedio (n/2 comparaciones).
        /// No necesita que los datos estén ordenados.
        /// </summary>
        /// <returns>Índice del primer elemento que cumple la condición, o -1.</returns>
        public static int Secuencial<T>(T[] arreglo, Predicate<T> condicion)
        {
            if (arreglo == null) throw new ArgumentNullException(nameof(arreglo));
            if (condicion == null) throw new ArgumentNullException(nameof(condicion));
            for (int i = 0; i < arreglo.Length; i++)
                if (condicion(arreglo[i])) return i;
            return -1;
        }

        /// <summary>
        /// Búsqueda binaria iterativa sobre un arreglo ORDENADO: descarta la mitad en cada paso. O(log n).
        /// </summary>
        /// <param name="comparar">Compara el elemento del arreglo contra la clave buscada (negativo si el elemento es menor).</param>
        /// <returns>Índice encontrado o -1.</returns>
        public static int Binaria<T, TClave>(T[] ordenado, TClave clave, Func<T, TClave, int> comparar)
        {
            if (ordenado == null) throw new ArgumentNullException(nameof(ordenado));
            if (comparar == null) throw new ArgumentNullException(nameof(comparar));
            int inicio = 0, fin = ordenado.Length - 1;
            while (inicio <= fin)
            {
                int medio = inicio + (fin - inicio) / 2; // evita desbordamiento de (inicio + fin)
                int c = comparar(ordenado[medio], clave);
                if (c == 0) return medio;
                if (c < 0) inicio = medio + 1;
                else fin = medio - 1;
            }
            return -1;
        }
    }
}
