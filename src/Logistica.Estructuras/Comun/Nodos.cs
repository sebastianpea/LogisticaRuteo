namespace Logistica.Estructuras
{
    /// <summary>
    /// Nodo de enlace simple. Es la unidad de memoria dinámica de listas, pilas y colas enlazadas:
    /// cada nodo se reserva en el montón (heap administrado) al insertar y queda libre para el
    /// recolector de basura cuando ya ninguna referencia apunta a él.
    /// </summary>
    public sealed class NodoSimple<T>
    {
        public T Valor { get; set; }
        public NodoSimple<T>? Siguiente { get; set; }

        public NodoSimple(T valor, NodoSimple<T>? siguiente = null)
        {
            Valor = valor;
            Siguiente = siguiente;
        }
    }

    /// <summary>
    /// Nodo del Árbol Binario de Búsqueda. Guarda la altura del subárbol para el autobalanceo AVL.
    /// </summary>
    public sealed class NodoArbol<TClave, TValor>
    {
        public TClave Clave { get; internal set; }
        public TValor Valor { get; internal set; }
        public NodoArbol<TClave, TValor>? Izquierdo { get; internal set; }
        public NodoArbol<TClave, TValor>? Derecho { get; internal set; }

        /// <summary>Altura del subárbol con raíz en este nodo (una hoja tiene altura 1).</summary>
        public int Altura { get; internal set; }

        public NodoArbol(TClave clave, TValor valor)
        {
            Clave = clave;
            Valor = valor;
            Altura = 1;
        }
    }
}
