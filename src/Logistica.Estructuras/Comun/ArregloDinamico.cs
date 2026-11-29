using System;
using System.Collections;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Arreglo que crece solo (equivalente propio de List&lt;T&gt;, programado desde cero).
    /// Cuando se llena, reserva un arreglo del doble de tamaño y copia los elementos,
    /// por lo que Agregar cuesta O(1) amortizado.
    /// </summary>
    /// <remarks>
    /// Complejidad: Agregar O(1) amortizado · Obtener/Asignar por índice O(1) ·
    /// EliminarEn O(n) · Espacio O(n).
    /// Se implementa IEnumerable&lt;T&gt; solo para poder recorrerlo con foreach;
    /// no se usa ninguna colección nativa internamente.
    /// </remarks>
    public class ArregloDinamico<T> : IEnumerable<T>
    {
        private const int CapacidadInicial = 8;
        private T[] _elementos;

        public int Cantidad { get; private set; }
        public int Capacidad => _elementos.Length;
        public bool EstaVacio => Cantidad == 0;

        public ArregloDinamico(int capacidadInicial = CapacidadInicial)
        {
            if (capacidadInicial < 1)
                throw new ArgumentOutOfRangeException(nameof(capacidadInicial), "La capacidad debe ser mayor que cero.");
            _elementos = new T[capacidadInicial];
        }

        public T this[int indice]
        {
            get
            {
                ValidarIndice(indice);
                return _elementos[indice];
            }
            set
            {
                ValidarIndice(indice);
                _elementos[indice] = value;
            }
        }

        public void Agregar(T elemento)
        {
            if (Cantidad == _elementos.Length)
                Redimensionar(_elementos.Length * 2);
            _elementos[Cantidad++] = elemento;
        }

        /// <summary>Elimina el elemento de la posición indicada recorriendo los siguientes una posición a la izquierda.</summary>
        public void EliminarEn(int indice)
        {
            ValidarIndice(indice);
            for (int i = indice; i < Cantidad - 1; i++)
                _elementos[i] = _elementos[i + 1];
            Cantidad--;
            _elementos[Cantidad] = default!; // se suelta la referencia para que el GC pueda liberar el objeto
        }

        /// <summary>Elimina la primera aparición que cumpla la condición. Devuelve true si eliminó algo.</summary>
        public bool EliminarPrimero(Predicate<T> condicion)
        {
            int indice = BuscarIndice(condicion);
            if (indice < 0) return false;
            EliminarEn(indice);
            return true;
        }

        /// <summary>Búsqueda secuencial O(n): devuelve el índice del primer elemento que cumple la condición o -1.</summary>
        public int BuscarIndice(Predicate<T> condicion)
        {
            for (int i = 0; i < Cantidad; i++)
                if (condicion(_elementos[i])) return i;
            return -1;
        }

        /// <summary>Vacía el arreglo y suelta todas las referencias (evita retener memoria).</summary>
        public void Limpiar()
        {
            for (int i = 0; i < Cantidad; i++) _elementos[i] = default!;
            Cantidad = 0;
        }

        /// <summary>Copia los elementos a un arreglo nativo del tamaño exacto (para ordenar o mostrar).</summary>
        public T[] ACopiaArreglo()
        {
            var copia = new T[Cantidad];
            for (int i = 0; i < Cantidad; i++) copia[i] = _elementos[i];
            return copia;
        }

        private void Redimensionar(int nuevaCapacidad)
        {
            var nuevo = new T[nuevaCapacidad];
            for (int i = 0; i < Cantidad; i++) nuevo[i] = _elementos[i];
            _elementos = nuevo; // el arreglo anterior queda sin referencias y el GC lo libera
        }

        private void ValidarIndice(int indice)
        {
            if (indice < 0 || indice >= Cantidad)
                throw new ArgumentOutOfRangeException(nameof(indice), $"Índice {indice} fuera de rango (0..{Cantidad - 1}).");
        }

        public IEnumerator<T> GetEnumerator()
        {
            for (int i = 0; i < Cantidad; i++) yield return _elementos[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
