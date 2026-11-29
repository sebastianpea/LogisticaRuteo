using System;
using System.Collections;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Contrato común de los buffers de recepción de paquetes (cola FIFO).
    /// Permite cambiar entre el buffer estático y el dinámico sin modificar el servicio que lo usa
    /// (principio de inversión de dependencias).
    /// </summary>
    public interface IBufferRecepcion<T> : IEnumerable<T>
    {
        int Cantidad { get; }
        bool EstaVacio { get; }
        bool EstaLleno { get; }
        void Encolar(T elemento);
        T Desencolar();
        T Frente();
        void Limpiar();
    }

    /// <summary>
    /// Buffer de recepción ESTÁTICO: cola circular sobre un arreglo de tamaño fijo.
    /// Reserva toda su memoria al crearse (capacidad × tamaño de referencia) y nunca crece.
    /// </summary>
    /// <remarks>
    /// Ventaja: memoria predecible y contigua, sin reservas durante la operación.
    /// Desventaja: si llegan más paquetes que la capacidad, se produce desbordamiento.
    /// Complejidad: Encolar O(1) · Desencolar O(1) · Espacio O(capacidad).
    /// </remarks>
    public class ColaCircular<T> : IBufferRecepcion<T>
    {
        private readonly T[] _datos;
        private int _frente;   // índice del primer elemento
        private int _final;    // índice donde se insertará el siguiente

        public int Cantidad { get; private set; }
        public int Capacidad => _datos.Length;
        public bool EstaVacio => Cantidad == 0;
        public bool EstaLleno => Cantidad == _datos.Length;

        public ColaCircular(int capacidad)
        {
            if (capacidad < 1)
                throw new ArgumentOutOfRangeException(nameof(capacidad), "La capacidad debe ser mayor que cero.");
            _datos = new T[capacidad];
        }

        /// <exception cref="DesbordamientoException">Si el buffer está lleno.</exception>
        public void Encolar(T elemento)
        {
            if (EstaLleno) throw new DesbordamientoException("ColaCircular", Capacidad);
            _datos[_final] = elemento;
            _final = (_final + 1) % _datos.Length; // aritmética modular: el arreglo "da la vuelta"
            Cantidad++;
        }

        /// <exception cref="EstructuraVaciaException">Si el buffer está vacío.</exception>
        public T Desencolar()
        {
            if (EstaVacio) throw new EstructuraVaciaException("ColaCircular");
            T elemento = _datos[_frente];
            _datos[_frente] = default!; // se suelta la referencia
            _frente = (_frente + 1) % _datos.Length;
            Cantidad--;
            return elemento;
        }

        public T Frente()
        {
            if (EstaVacio) throw new EstructuraVaciaException("ColaCircular");
            return _datos[_frente];
        }

        public void Limpiar()
        {
            for (int i = 0; i < _datos.Length; i++) _datos[i] = default!;
            _frente = _final = Cantidad = 0;
        }

        public IEnumerator<T> GetEnumerator()
        {
            for (int i = 0; i < Cantidad; i++)
                yield return _datos[(_frente + i) % _datos.Length];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// Buffer de recepción DINÁMICO: cola FIFO con nodos enlazados.
    /// Reserva un nodo por paquete solo cuando llega y lo libera al despacharlo.
    /// </summary>
    /// <remarks>
    /// Ventaja: no se desborda (crece mientras haya memoria) y no desperdicia espacio cuando está vacío.
    /// Desventaja: cada nodo agrega una referencia extra (≈8 bytes en 64 bits) y la memoria no es contigua.
    /// Complejidad: Encolar O(1) · Desencolar O(1) · Espacio O(n).
    /// </remarks>
    public class ColaEnlazada<T> : IBufferRecepcion<T>
    {
        private readonly ListaEnlazada<T> _lista = new ListaEnlazada<T>();

        public int Cantidad => _lista.Cantidad;
        public bool EstaVacio => _lista.EstaVacia;
        public bool EstaLleno => false;

        public void Encolar(T elemento) => _lista.AgregarAlFinal(elemento);

        public T Desencolar()
        {
            if (EstaVacio) throw new EstructuraVaciaException("ColaEnlazada");
            return _lista.QuitarPrimero();
        }

        public T Frente()
        {
            if (EstaVacio) throw new EstructuraVaciaException("ColaEnlazada");
            return _lista.Primero;
        }

        public void Limpiar() => _lista.Limpiar();

        public IEnumerator<T> GetEnumerator() => _lista.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
