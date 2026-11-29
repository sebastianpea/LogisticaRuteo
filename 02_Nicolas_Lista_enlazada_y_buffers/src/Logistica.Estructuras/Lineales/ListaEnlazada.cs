using System;
using System.Collections;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Lista simplemente enlazada con referencia a la cabeza y a la cola.
    /// Se usa como lista de adyacencia del grafo y como cadena de colisiones de la Tabla Hash.
    /// </summary>
    /// <remarks>
    /// Complejidad: AgregarAlInicio O(1) · AgregarAlFinal O(1) · Buscar/Eliminar O(n) · Espacio O(n).
    /// </remarks>
    public class ListaEnlazada<T> : IEnumerable<T>
    {
        private NodoSimple<T>? _cabeza;
        private NodoSimple<T>? _cola;

        public int Cantidad { get; private set; }
        public bool EstaVacia => _cabeza == null;

        /// <summary>Primer elemento de la lista.</summary>
        /// <exception cref="EstructuraVaciaException">Si la lista está vacía.</exception>
        public T Primero => _cabeza != null ? _cabeza.Valor : throw new EstructuraVaciaException("ListaEnlazada");

        public void AgregarAlInicio(T valor)
        {
            _cabeza = new NodoSimple<T>(valor, _cabeza);
            if (_cola == null) _cola = _cabeza;
            Cantidad++;
        }

        public void AgregarAlFinal(T valor)
        {
            var nuevo = new NodoSimple<T>(valor);
            if (_cola == null)
            {
                _cabeza = _cola = nuevo;
            }
            else
            {
                _cola.Siguiente = nuevo;
                _cola = nuevo;
            }
            Cantidad++;
        }

        /// <summary>Quita y devuelve el primer elemento (usado por la cola enlazada).</summary>
        public T QuitarPrimero()
        {
            if (_cabeza == null) throw new EstructuraVaciaException("ListaEnlazada");
            var nodo = _cabeza;
            _cabeza = nodo.Siguiente;
            if (_cabeza == null) _cola = null;
            nodo.Siguiente = null; // se desenlaza el nodo: queda sin referencias y el GC lo libera
            Cantidad--;
            return nodo.Valor;
        }

        /// <summary>Devuelve el primer elemento que cumple la condición (búsqueda secuencial).</summary>
        public bool Buscar(Predicate<T> condicion, out T encontrado)
        {
            for (var actual = _cabeza; actual != null; actual = actual.Siguiente)
            {
                if (condicion(actual.Valor))
                {
                    encontrado = actual.Valor;
                    return true;
                }
            }
            encontrado = default!;
            return false;
        }

        /// <summary>Elimina el primer elemento que cumple la condición. Devuelve true si se eliminó.</summary>
        public bool Eliminar(Predicate<T> condicion)
        {
            NodoSimple<T>? anterior = null;
            for (var actual = _cabeza; actual != null; anterior = actual, actual = actual.Siguiente)
            {
                if (!condicion(actual.Valor)) continue;

                if (anterior == null) _cabeza = actual.Siguiente;
                else anterior.Siguiente = actual.Siguiente;

                if (actual == _cola) _cola = anterior;
                actual.Siguiente = null;
                Cantidad--;
                return true;
            }
            return false;
        }

        /// <summary>Vacía la lista desenlazando cada nodo para no dejar referencias colgando.</summary>
        public void Limpiar()
        {
            var actual = _cabeza;
            while (actual != null)
            {
                var siguiente = actual.Siguiente;
                actual.Siguiente = null;
                actual = siguiente;
            }
            _cabeza = _cola = null;
            Cantidad = 0;
        }

        public IEnumerator<T> GetEnumerator()
        {
            for (var actual = _cabeza; actual != null; actual = actual.Siguiente)
                yield return actual.Valor;
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
