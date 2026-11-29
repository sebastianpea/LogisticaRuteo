using System;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Cola de prioridad implementada desde cero con un MONTÍCULO BINARIO (heap mínimo) sobre un arreglo.
    /// El elemento con mayor prioridad (el "menor" según el comparador) siempre está en la raíz, índice 0.
    /// </summary>
    /// <remarks>
    /// <para>Relación padre-hijo en el arreglo: padre(i) = (i-1)/2 · izq(i) = 2i+1 · der(i) = 2i+2.</para>
    /// <para>Complejidad: Encolar O(log n) · Desencolar O(log n) · VerFrente O(1) · Espacio O(n).</para>
    /// <para>Estabilidad: a igual prioridad se respeta el orden de llegada (FIFO) porque cada elemento
    /// guarda un número de secuencia que desempata. Así, entre dos envíos express, sale primero el que llegó antes.</para>
    /// <para>Memoria dinámica: el arreglo interno se duplica al llenarse y se reduce a la mitad
    /// cuando queda ocupado a menos de una cuarta parte.</para>
    /// </remarks>
    public class ColaPrioridad<T>
    {
        private struct Entrada
        {
            public T Valor;
            public long Secuencia;
        }

        private const int CapacidadInicial = 16;
        private Entrada[] _heap;
        private readonly Comparison<T> _comparar;
        private long _siguienteSecuencia;

        public int Cantidad { get; private set; }
        public bool EstaVacia => Cantidad == 0;

        /// <param name="comparar">Devuelve un número negativo si el primer argumento debe salir antes que el segundo.</param>
        public ColaPrioridad(Comparison<T> comparar, int capacidadInicial = CapacidadInicial)
        {
            _comparar = comparar ?? throw new ArgumentNullException(nameof(comparar));
            _heap = new Entrada[Math.Max(1, capacidadInicial)];
        }

        public void Encolar(T valor)
        {
            if (Cantidad == _heap.Length) Redimensionar(_heap.Length * 2);
            _heap[Cantidad] = new Entrada { Valor = valor, Secuencia = _siguienteSecuencia++ };
            Flotar(Cantidad);
            Cantidad++;
        }

        /// <summary>Extrae el elemento de mayor prioridad.</summary>
        /// <exception cref="EstructuraVaciaException">Si la cola está vacía.</exception>
        public T Desencolar()
        {
            if (Cantidad == 0) throw new EstructuraVaciaException("ColaPrioridad");
            T raiz = _heap[0].Valor;
            Cantidad--;
            _heap[0] = _heap[Cantidad];   // el último pasa a la raíz…
            _heap[Cantidad] = default;     // …y se suelta su referencia
            if (Cantidad > 0) Hundir(0);  // …y se hunde hasta su lugar

            if (_heap.Length > CapacidadInicial && Cantidad < _heap.Length / 4)
                Redimensionar(_heap.Length / 2);
            return raiz;
        }

        public bool IntentarDesencolar(out T valor)
        {
            if (Cantidad == 0)
            {
                valor = default!;
                return false;
            }
            valor = Desencolar();
            return true;
        }

        /// <exception cref="EstructuraVaciaException">Si la cola está vacía.</exception>
        public T VerFrente()
        {
            if (Cantidad == 0) throw new EstructuraVaciaException("ColaPrioridad");
            return _heap[0].Valor;
        }

        public void Limpiar()
        {
            for (int i = 0; i < Cantidad; i++) _heap[i] = default;
            Cantidad = 0;
        }

        /// <summary>
        /// Devuelve los elementos en el orden en que saldrían, sin modificar la cola
        /// (se trabaja sobre una copia del montículo). Costo O(n log n); se usa solo para mostrar en pantalla.
        /// </summary>
        public T[] ObtenerEnOrdenDeSalida()
        {
            var copia = new ColaPrioridad<T>(_comparar, Math.Max(1, Cantidad));
            for (int i = 0; i < Cantidad; i++) copia._heap[i] = _heap[i];
            copia.Cantidad = Cantidad;
            var resultado = new T[Cantidad];
            for (int i = 0; i < resultado.Length; i++) resultado[i] = copia.Desencolar();
            return resultado;
        }

        /// <summary>Recorre el arreglo interno tal como está (orden de montículo, no de salida).</summary>
        public IEnumerable<T> RecorrerMonticulo()
        {
            for (int i = 0; i < Cantidad; i++) yield return _heap[i].Valor;
        }

        /// <summary>Comprueba la propiedad del montículo (padre ≤ hijos). Útil para pruebas unitarias.</summary>
        public bool CumplePropiedadDeMonticulo()
        {
            for (int i = 1; i < Cantidad; i++)
                if (Comparar(i, (i - 1) / 2) < 0) return false;
            return true;
        }

        // ---------- operaciones internas del montículo ----------

        /// <summary>Sube el elemento mientras tenga más prioridad que su padre (sift-up).</summary>
        private void Flotar(int i)
        {
            while (i > 0)
            {
                int padre = (i - 1) / 2;
                if (Comparar(i, padre) >= 0) break;
                Intercambiar(i, padre);
                i = padre;
            }
        }

        /// <summary>Baja el elemento mientras algún hijo tenga más prioridad (sift-down).</summary>
        private void Hundir(int i)
        {
            while (true)
            {
                int izq = 2 * i + 1, der = izq + 1, menor = i;
                if (izq < Cantidad && Comparar(izq, menor) < 0) menor = izq;
                if (der < Cantidad && Comparar(der, menor) < 0) menor = der;
                if (menor == i) return;
                Intercambiar(i, menor);
                i = menor;
            }
        }

        private int Comparar(int a, int b)
        {
            int c = _comparar(_heap[a].Valor, _heap[b].Valor);
            return c != 0 ? c : _heap[a].Secuencia.CompareTo(_heap[b].Secuencia);
        }

        private void Intercambiar(int a, int b) => (_heap[a], _heap[b]) = (_heap[b], _heap[a]);

        private void Redimensionar(int nuevaCapacidad)
        {
            var nuevo = new Entrada[nuevaCapacidad];
            for (int i = 0; i < Cantidad; i++) nuevo[i] = _heap[i];
            _heap = nuevo;
        }
    }
}
