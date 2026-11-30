using System;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Árbol Binario de Búsqueda (ABB) con autobalanceo AVL.
    /// Regla del ABB: claves menores a la izquierda, mayores a la derecha.
    /// Regla AVL: en cada nodo, la diferencia de altura entre sus subárboles es -1, 0 o 1.
    /// </summary>
    /// <remarks>
    /// <para><b>Por qué AVL:</b> los números de guía se generan en orden creciente (CZL-000001, CZL-000002…).
    /// En un ABB simple, insertar claves ordenadas produce un árbol degenerado (una "lista"), con búsquedas O(n)
    /// y recursión de profundidad n (riesgo de desbordamiento de pila con 100,000 guías).
    /// Con las rotaciones AVL la altura queda acotada por ≈1.44·log2(n), así que se garantiza O(log n).</para>
    /// <para>Complejidad: Insertar, Buscar, Eliminar O(log n) en el peor caso · Recorrido InOrden O(n) ·
    /// Búsqueda por rango O(log n + k) · Espacio O(n).</para>
    /// <para>Complementa a la Tabla Hash: la hash es más rápida para buscar una guía exacta,
    /// pero solo el árbol permite listar las guías ordenadas o consultar un rango.</para>
    /// </remarks>
    public class ArbolBinarioBusqueda<TClave, TValor> where TClave : notnull
    {
        private readonly IComparer<TClave> _comparador;

        /// <param name="comparador">Criterio de orden de las claves. Para cadenas conviene StringComparer.Ordinal
        /// (compara por código de carácter: más rápido y sin reglas culturales).</param>
        public ArbolBinarioBusqueda(IComparer<TClave>? comparador = null)
        {
            _comparador = comparador ?? Comparer<TClave>.Default;
        }

        public NodoArbol<TClave, TValor>? Raiz { get; private set; }
        public int Cantidad { get; private set; }
        public bool EstaVacio => Raiz == null;

        /// <summary>Altura del árbol (0 si está vacío).</summary>
        public int Altura => AlturaDe(Raiz);

        /// <summary>Número de rotaciones realizadas (estadística para el reporte).</summary>
        public long Rotaciones { get; private set; }

        // ======================= INSERCIÓN =======================

        /// <exception cref="ClaveDuplicadaException">Si la clave ya existe.</exception>
        public void Insertar(TClave clave, TValor valor)
        {
            if (clave == null) throw new ArgumentNullException(nameof(clave));
            Raiz = Insertar(Raiz, clave, valor);
            Cantidad++;
        }

        private NodoArbol<TClave, TValor> Insertar(NodoArbol<TClave, TValor>? nodo, TClave clave, TValor valor)
        {
            if (nodo == null) return new NodoArbol<TClave, TValor>(clave, valor);

            int c = _comparador.Compare(clave, nodo.Clave);
            if (c < 0) nodo.Izquierdo = Insertar(nodo.Izquierdo, clave, valor);
            else if (c > 0) nodo.Derecho = Insertar(nodo.Derecho, clave, valor);
            else throw new ClaveDuplicadaException(clave);

            return Balancear(nodo);
        }

        // ======================= BÚSQUEDA =======================

        /// <summary>Búsqueda iterativa: baja por la izquierda o la derecha según la comparación.</summary>
        public bool Buscar(TClave clave, out TValor valor)
        {
            var actual = Raiz;
            while (actual != null)
            {
                int c = _comparador.Compare(clave, actual.Clave);
                if (c == 0)
                {
                    valor = actual.Valor;
                    return true;
                }
                actual = c < 0 ? actual.Izquierdo : actual.Derecho;
            }
            valor = default!;
            return false;
        }

        /// <summary>Busca y devuelve el camino de claves visitadas desde la raíz (traza del algoritmo).</summary>
        public bool BuscarConTraza(TClave clave, out TValor valor, ArregloDinamico<TClave> camino)
        {
            var actual = Raiz;
            while (actual != null)
            {
                camino.Agregar(actual.Clave);
                int c = _comparador.Compare(clave, actual.Clave);
                if (c == 0)
                {
                    valor = actual.Valor;
                    return true;
                }
                actual = c < 0 ? actual.Izquierdo : actual.Derecho;
            }
            valor = default!;
            return false;
        }

        public bool Contiene(TClave clave) => Buscar(clave, out _);

        public TClave Minimo()
        {
            if (Raiz == null) throw new EstructuraVaciaException("ArbolBinarioBusqueda");
            return MinimoDe(Raiz).Clave;
        }

        public TClave Maximo()
        {
            var actual = Raiz ?? throw new EstructuraVaciaException("ArbolBinarioBusqueda");
            while (actual.Derecho != null) actual = actual.Derecho;
            return actual.Clave;
        }

        // ======================= ELIMINACIÓN =======================

        /// <summary>
        /// Elimina la clave. Casos: (1) hoja → se quita; (2) un hijo → el hijo ocupa su lugar;
        /// (3) dos hijos → se copia el sucesor in-orden (mínimo del subárbol derecho) y se elimina ese sucesor.
        /// </summary>
        public bool Eliminar(TClave clave)
        {
            bool eliminado = false;
            Raiz = Eliminar(Raiz, clave, ref eliminado);
            if (eliminado) Cantidad--;
            return eliminado;
        }

        private NodoArbol<TClave, TValor>? Eliminar(NodoArbol<TClave, TValor>? nodo, TClave clave, ref bool eliminado)
        {
            if (nodo == null) return null;

            int c = _comparador.Compare(clave, nodo.Clave);
            if (c < 0)
            {
                nodo.Izquierdo = Eliminar(nodo.Izquierdo, clave, ref eliminado);
            }
            else if (c > 0)
            {
                nodo.Derecho = Eliminar(nodo.Derecho, clave, ref eliminado);
            }
            else
            {
                eliminado = true;
                if (nodo.Izquierdo == null || nodo.Derecho == null)
                {
                    // Casos 1 y 2: se devuelve el único hijo (o null) y el nodo queda sin referencias.
                    var hijo = nodo.Izquierdo ?? nodo.Derecho;
                    nodo.Izquierdo = nodo.Derecho = null;
                    return hijo;
                }

                // Caso 3: dos hijos → sucesor in-orden.
                var sucesor = MinimoDe(nodo.Derecho);
                nodo.Clave = sucesor.Clave;
                nodo.Valor = sucesor.Valor;
                bool ignorar = false;
                nodo.Derecho = Eliminar(nodo.Derecho, sucesor.Clave, ref ignorar);
            }
            return Balancear(nodo);
        }

        // ======================= RECORRIDOS (recursivos) =======================

        /// <summary>Recorrido in-orden (izquierdo, raíz, derecho): devuelve las claves ordenadas.</summary>
        public ArregloDinamico<TValor> RecorrerInOrden()
        {
            var resultado = new ArregloDinamico<TValor>(Math.Max(1, Cantidad));
            InOrden(Raiz, resultado);
            return resultado;
        }

        public ArregloDinamico<TClave> ClavesPreOrden()
        {
            var resultado = new ArregloDinamico<TClave>(Math.Max(1, Cantidad));
            PreOrden(Raiz, resultado);
            return resultado;
        }

        public ArregloDinamico<TClave> ClavesPostOrden()
        {
            var resultado = new ArregloDinamico<TClave>(Math.Max(1, Cantidad));
            PostOrden(Raiz, resultado);
            return resultado;
        }

        /// <summary>Valores cuya clave está en [desde, hasta]. Poda las ramas que quedan fuera del rango.</summary>
        public ArregloDinamico<TValor> BuscarRango(TClave desde, TClave hasta)
        {
            var resultado = new ArregloDinamico<TValor>();
            Rango(Raiz, desde, hasta, resultado);
            return resultado;
        }

        private static void InOrden(NodoArbol<TClave, TValor>? nodo, ArregloDinamico<TValor> salida)
        {
            if (nodo == null) return;
            InOrden(nodo.Izquierdo, salida);
            salida.Agregar(nodo.Valor);
            InOrden(nodo.Derecho, salida);
        }

        private static void PreOrden(NodoArbol<TClave, TValor>? nodo, ArregloDinamico<TClave> salida)
        {
            if (nodo == null) return;
            salida.Agregar(nodo.Clave);
            PreOrden(nodo.Izquierdo, salida);
            PreOrden(nodo.Derecho, salida);
        }

        private static void PostOrden(NodoArbol<TClave, TValor>? nodo, ArregloDinamico<TClave> salida)
        {
            if (nodo == null) return;
            PostOrden(nodo.Izquierdo, salida);
            PostOrden(nodo.Derecho, salida);
            salida.Agregar(nodo.Clave);
        }

        private void Rango(NodoArbol<TClave, TValor>? nodo, TClave desde, TClave hasta, ArregloDinamico<TValor> salida)
        {
            if (nodo == null) return;
            if (_comparador.Compare(desde, nodo.Clave) < 0) Rango(nodo.Izquierdo, desde, hasta, salida);
            if (_comparador.Compare(desde, nodo.Clave) <= 0 && _comparador.Compare(hasta, nodo.Clave) >= 0) salida.Agregar(nodo.Valor);
            if (_comparador.Compare(hasta, nodo.Clave) > 0) Rango(nodo.Derecho, desde, hasta, salida);
        }

        /// <summary>Verifica las reglas del ABB y del AVL en todo el árbol (para pruebas unitarias).</summary>
        public bool EsValido() => Validar(Raiz, default, false, default, false);

        private bool Validar(NodoArbol<TClave, TValor>? nodo, TClave? min, bool hayMin, TClave? max, bool hayMax)
        {
            if (nodo == null) return true;
            if (hayMin && _comparador.Compare(nodo.Clave, min!) <= 0) return false;
            if (hayMax && _comparador.Compare(nodo.Clave, max!) >= 0) return false;
            if (Math.Abs(FactorBalance(nodo)) > 1) return false;
            if (nodo.Altura != 1 + Math.Max(AlturaDe(nodo.Izquierdo), AlturaDe(nodo.Derecho))) return false;
            return Validar(nodo.Izquierdo, min, hayMin, nodo.Clave, true)
                && Validar(nodo.Derecho, nodo.Clave, true, max, hayMax);
        }

        public void Limpiar()
        {
            Raiz = null; // los nodos quedan inalcanzables y el GC libera todo el árbol
            Cantidad = 0;
        }

        // ======================= BALANCEO AVL =======================

        private static int AlturaDe(NodoArbol<TClave, TValor>? n) => n?.Altura ?? 0;

        private static int FactorBalance(NodoArbol<TClave, TValor> n) => AlturaDe(n.Izquierdo) - AlturaDe(n.Derecho);

        private static void ActualizarAltura(NodoArbol<TClave, TValor> n) =>
            n.Altura = 1 + Math.Max(AlturaDe(n.Izquierdo), AlturaDe(n.Derecho));

        private NodoArbol<TClave, TValor> Balancear(NodoArbol<TClave, TValor> nodo)
        {
            ActualizarAltura(nodo);
            int balance = FactorBalance(nodo);

            if (balance > 1) // cargado a la izquierda
            {
                if (FactorBalance(nodo.Izquierdo!) < 0) nodo.Izquierdo = RotarIzquierda(nodo.Izquierdo!); // caso izquierda-derecha
                return RotarDerecha(nodo);                                                               // caso izquierda-izquierda
            }
            if (balance < -1) // cargado a la derecha
            {
                if (FactorBalance(nodo.Derecho!) > 0) nodo.Derecho = RotarDerecha(nodo.Derecho!);       // caso derecha-izquierda
                return RotarIzquierda(nodo);                                                             // caso derecha-derecha
            }
            return nodo;
        }

        private NodoArbol<TClave, TValor> RotarDerecha(NodoArbol<TClave, TValor> y)
        {
            var x = y.Izquierdo!;
            y.Izquierdo = x.Derecho;
            x.Derecho = y;
            ActualizarAltura(y);
            ActualizarAltura(x);
            Rotaciones++;
            return x;
        }

        private NodoArbol<TClave, TValor> RotarIzquierda(NodoArbol<TClave, TValor> x)
        {
            var y = x.Derecho!;
            x.Derecho = y.Izquierdo;
            y.Izquierdo = x;
            ActualizarAltura(x);
            ActualizarAltura(y);
            Rotaciones++;
            return y;
        }

        private static NodoArbol<TClave, TValor> MinimoDe(NodoArbol<TClave, TValor> nodo)
        {
            while (nodo.Izquierdo != null) nodo = nodo.Izquierdo;
            return nodo;
        }
    }
}
