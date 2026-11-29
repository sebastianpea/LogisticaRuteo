using System;
using System.Collections;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Pila LIFO (último en entrar, primero en salir) implementada con nodos enlazados.
    /// En el sistema guarda la traza de auditoría: la última operación es la primera que se revierte.
    /// </summary>
    /// <remarks>
    /// Complejidad: Apilar O(1) · Desapilar O(1) · Cima O(1) · Espacio O(n).
    /// Admite una capacidad máxima opcional para evitar que el historial crezca sin límite;
    /// al superarla lanza <see cref="DesbordamientoException"/>.
    /// </remarks>
    public class Pila<T> : IEnumerable<T>
    {
        private NodoSimple<T>? _cima;

        public int Cantidad { get; private set; }

        /// <summary>Capacidad máxima; 0 significa "sin límite" (solo la memoria disponible).</summary>
        public int CapacidadMaxima { get; }

        public bool EstaVacia => _cima == null;
        public bool EstaLlena => CapacidadMaxima > 0 && Cantidad >= CapacidadMaxima;

        public Pila(int capacidadMaxima = 0)
        {
            if (capacidadMaxima < 0)
                throw new ArgumentOutOfRangeException(nameof(capacidadMaxima), "La capacidad no puede ser negativa.");
            CapacidadMaxima = capacidadMaxima;
        }

        /// <exception cref="DesbordamientoException">Si la pila tiene capacidad máxima y ya está llena.</exception>
        public void Apilar(T valor)
        {
            if (EstaLlena) throw new DesbordamientoException("Pila", CapacidadMaxima);
            _cima = new NodoSimple<T>(valor, _cima);
            Cantidad++;
        }

        /// <exception cref="EstructuraVaciaException">Si la pila está vacía.</exception>
        public T Desapilar()
        {
            if (_cima == null) throw new EstructuraVaciaException("Pila");
            var nodo = _cima;
            _cima = nodo.Siguiente;
            nodo.Siguiente = null; // se desenlaza para que el GC libere el nodo
            Cantidad--;
            return nodo.Valor;
        }

        /// <summary>Consulta el elemento de la cima sin quitarlo.</summary>
        /// <exception cref="EstructuraVaciaException">Si la pila está vacía.</exception>
        public T Cima()
        {
            if (_cima == null) throw new EstructuraVaciaException("Pila");
            return _cima.Valor;
        }

        public bool IntentarDesapilar(out T valor)
        {
            if (_cima == null)
            {
                valor = default!;
                return false;
            }
            valor = Desapilar();
            return true;
        }

        public void Limpiar()
        {
            while (_cima != null)
            {
                var siguiente = _cima.Siguiente;
                _cima.Siguiente = null;
                _cima = siguiente;
            }
            Cantidad = 0;
        }

        /// <summary>Recorre de la cima hacia el fondo (orden en que se revertirían las operaciones).</summary>
        public IEnumerator<T> GetEnumerator()
        {
            for (var actual = _cima; actual != null; actual = actual.Siguiente)
                yield return actual.Valor;
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
