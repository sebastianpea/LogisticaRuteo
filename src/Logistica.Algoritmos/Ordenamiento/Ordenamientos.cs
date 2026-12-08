using System;

namespace Logistica.Algoritmos
{
    /// <summary>
    /// Métodos de ordenamiento interno programados desde cero. Todos reciben un arreglo y un comparador
    /// (Comparison&lt;T&gt;), así sirven para ordenar paquetes por peso, código postal o urgencia.
    /// </summary>
    /// <remarks>
    /// | Algoritmo | Mejor | Promedio | Peor | Espacio extra | Estable |
    /// |-----------|-------|----------|------|---------------|---------|
    /// | QuickSort (3 vías, mediana de 3) | O(n) con muchas claves iguales | O(n log n) | O(n²) (muy improbable) | O(log n) | No |
    /// | MergeSort | O(n log n) | O(n log n) | O(n log n) | O(n) | Sí |
    /// | HeapSort | O(n log n) | O(n log n) | O(n log n) | O(1) | No |
    /// | Inserción | O(n) | O(n²) | O(n²) | O(1) | Sí |
    /// </remarks>
    public static class Ordenamientos
    {
        // ============================== QUICKSORT ==============================

        /// <summary>
        /// QuickSort con partición de TRES VÍAS (menores | iguales | mayores) y pivote por mediana de tres.
        /// </summary>
        /// <remarks>
        /// <para>La partición de tres vías es clave para este sistema: al ordenar por urgencia solo hay
        /// 2 valores (express / estándar). Un QuickSort clásico de 2 vías caería en O(n²) con tantas claves repetidas;
        /// el de 3 vías agrupa todas las iguales en una sola pasada y no vuelve a tocarlas.</para>
        /// <para>Se hace recursión solo sobre la parte más pequeña y se itera sobre la más grande,
        /// así la profundidad de la pila de llamadas queda en O(log n) incluso en el peor caso.</para>
        /// </remarks>
        public static void QuickSort<T>(T[] arreglo, Comparison<T> comparar)
        {
            Validar(arreglo, comparar);
            QuickSort(arreglo, 0, arreglo.Length - 1, comparar);
        }

        private static void QuickSort<T>(T[] a, int inicio, int fin, Comparison<T> comparar)
        {
            while (inicio < fin)
            {
                if (fin - inicio < UmbralInsercion) // en tramos pequeños, inserción es más rápida (menos llamadas)
                {
                    InsercionRango(a, inicio, fin, comparar);
                    return;
                }

                T pivote = MedianaDeTres(a, inicio, inicio + (fin - inicio) / 2, fin, comparar);

                // Partición de Dijkstra (bandera holandesa): [inicio, lt) < pivote, [lt, i) == pivote, (gt, fin] > pivote
                int lt = inicio, i = inicio, gt = fin;
                while (i <= gt)
                {
                    int c = comparar(a[i], pivote);
                    if (c < 0) Intercambiar(a, lt++, i++);
                    else if (c > 0) Intercambiar(a, i, gt--);
                    else i++;
                }

                // Recursión sobre la parte pequeña, iteración sobre la grande
                if (lt - inicio < fin - gt)
                {
                    QuickSort(a, inicio, lt - 1, comparar);
                    inicio = gt + 1;
                }
                else
                {
                    QuickSort(a, gt + 1, fin, comparar);
                    fin = lt - 1;
                }
            }
        }

        private static T MedianaDeTres<T>(T[] a, int i, int j, int k, Comparison<T> comparar)
        {
            if (comparar(a[j], a[i]) < 0) Intercambiar(a, i, j);
            if (comparar(a[k], a[i]) < 0) Intercambiar(a, i, k);
            if (comparar(a[k], a[j]) < 0) Intercambiar(a, j, k);
            return a[j];
        }

        // ============================== MERGESORT ==============================

        /// <summary>MergeSort descendente: divide a la mitad, ordena cada mitad y mezcla. Estable.</summary>
        public static void MergeSort<T>(T[] arreglo, Comparison<T> comparar)
        {
            Validar(arreglo, comparar);
            if (arreglo.Length < 2) return;
            var auxiliar = new T[arreglo.Length]; // un solo buffer auxiliar para toda la ejecución
            MergeSort(arreglo, auxiliar, 0, arreglo.Length - 1, comparar);
        }

        /// <summary>Bajo este tamaño de subarreglo, la inserción supera al MergeSort por su menor sobrecarga (valor típico 8–32).</summary>
        private const int UmbralInsercion = 16;

        private static void MergeSort<T>(T[] a, T[] aux, int inicio, int fin, Comparison<T> comparar)
        {
            if (fin - inicio < 16)
            {
                InsercionRango(a, inicio, fin, comparar);
                return;
            }
            int medio = inicio + (fin - inicio) / 2;
            MergeSort(a, aux, inicio, medio, comparar);
            MergeSort(a, aux, medio + 1, fin, comparar);
            if (comparar(a[medio], a[medio + 1]) <= 0) return; // ya están en orden: se ahorra la mezcla
            Mezclar(a, aux, inicio, medio, fin, comparar);
        }

        private static void Mezclar<T>(T[] a, T[] aux, int inicio, int medio, int fin, Comparison<T> comparar)
        {
            for (int k = inicio; k <= fin; k++) aux[k] = a[k];
            int i = inicio, j = medio + 1;
            for (int k = inicio; k <= fin; k++)
            {
                if (i > medio) a[k] = aux[j++];
                else if (j > fin) a[k] = aux[i++];
                else if (comparar(aux[j], aux[i]) < 0) a[k] = aux[j++];
                else a[k] = aux[i++]; // a igualdad toma el de la izquierda → estable
            }
        }

        // ============================== HEAPSORT ==============================

        /// <summary>HeapSort: construye un montículo máximo en el mismo arreglo y extrae la raíz n veces. O(1) de espacio extra.</summary>
        public static void HeapSort<T>(T[] arreglo, Comparison<T> comparar)
        {
            Validar(arreglo, comparar);
            int n = arreglo.Length;
            for (int i = n / 2 - 1; i >= 0; i--) Hundir(arreglo, i, n, comparar); // heapify en O(n)
            for (int fin = n - 1; fin > 0; fin--)
            {
                Intercambiar(arreglo, 0, fin); // el máximo va al final
                Hundir(arreglo, 0, fin, comparar);
            }
        }

        private static void Hundir<T>(T[] a, int i, int n, Comparison<T> comparar)
        {
            while (true)
            {
                int izq = 2 * i + 1, der = izq + 1, mayor = i;
                if (izq < n && comparar(a[izq], a[mayor]) > 0) mayor = izq;
                if (der < n && comparar(a[der], a[mayor]) > 0) mayor = der;
                if (mayor == i) return;
                Intercambiar(a, i, mayor);
                i = mayor;
            }
        }

        // ============================== INSERCIÓN ==============================

        /// <summary>Ordenamiento por inserción. Cuadrático: se incluye como referencia contra los O(n log n).</summary>
        public static void Insercion<T>(T[] arreglo, Comparison<T> comparar)
        {
            Validar(arreglo, comparar);
            InsercionRango(arreglo, 0, arreglo.Length - 1, comparar);
        }

        private static void InsercionRango<T>(T[] a, int inicio, int fin, Comparison<T> comparar)
        {
            for (int i = inicio + 1; i <= fin; i++)
            {
                T actual = a[i];
                int j = i - 1;
                while (j >= inicio && comparar(a[j], actual) > 0)
                {
                    a[j + 1] = a[j];
                    j--;
                }
                a[j + 1] = actual;
            }
        }

        // ============================== UTILIDADES ==============================

        /// <summary>Comprueba en O(n) que el arreglo esté ordenado según el comparador.</summary>
        public static bool EstaOrdenado<T>(T[] arreglo, Comparison<T> comparar)
        {
            for (int i = 1; i < arreglo.Length; i++)
                if (comparar(arreglo[i - 1], arreglo[i]) > 0) return false;
            return true;
        }

        private static void Intercambiar<T>(T[] a, int i, int j)
        {
            if (i == j) return;
            (a[i], a[j]) = (a[j], a[i]);
        }

        private static void Validar<T>(T[] arreglo, Comparison<T> comparar)
        {
            if (arreglo == null) throw new ArgumentNullException(nameof(arreglo));
            if (comparar == null) throw new ArgumentNullException(nameof(comparar));
        }
    }

    /// <summary>Identifica los algoritmos para el banco de pruebas y la interfaz.</summary>
    public enum AlgoritmoOrdenamiento
    {
        QuickSort,
        MergeSort,
        HeapSort,
        Insercion
    }

    public static class SelectorOrdenamiento
    {
        public static void Ordenar<T>(AlgoritmoOrdenamiento algoritmo, T[] arreglo, Comparison<T> comparar)
        {
            switch (algoritmo)
            {
                case AlgoritmoOrdenamiento.QuickSort: Ordenamientos.QuickSort(arreglo, comparar); break;
                case AlgoritmoOrdenamiento.MergeSort: Ordenamientos.MergeSort(arreglo, comparar); break;
                case AlgoritmoOrdenamiento.HeapSort: Ordenamientos.HeapSort(arreglo, comparar); break;
                case AlgoritmoOrdenamiento.Insercion: Ordenamientos.Insercion(arreglo, comparar); break;
                default: throw new ArgumentOutOfRangeException(nameof(algoritmo));
            }
        }

        /// <summary>Complejidad teórica esperada (caso promedio) como texto.</summary>
        public static string ComplejidadTeorica(AlgoritmoOrdenamiento algoritmo) =>
            algoritmo == AlgoritmoOrdenamiento.Insercion ? "O(n²)" : "O(n log n)";

        /// <summary>
        /// Memoria auxiliar teórica (además del arreglo a ordenar): MergeSort necesita un arreglo del mismo tamaño,
        /// QuickSort solo la pila de recursión (O(log n) con partición de 3 vías y recursión sobre la parte menor),
        /// HeapSort e Inserción ordenan en el mismo arreglo.
        /// </summary>
        public static string EspacioTeorico(AlgoritmoOrdenamiento algoritmo) => algoritmo switch
        {
            AlgoritmoOrdenamiento.MergeSort => "O(n)",
            AlgoritmoOrdenamiento.QuickSort => "O(log n)",
            _ => "O(1)"
        };

        /// <summary>true si conserva el orden relativo de claves iguales (importa al ordenar por urgencia).</summary>
        public static bool EsEstable(AlgoritmoOrdenamiento algoritmo) =>
            algoritmo == AlgoritmoOrdenamiento.MergeSort || algoritmo == AlgoritmoOrdenamiento.Insercion;
    }
}
