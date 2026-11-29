using System;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Se lanza al intentar leer o extraer un elemento de una estructura que no tiene elementos
    /// (por ejemplo, Desapilar en una pila vacía). Evita el "subdesbordamiento" (underflow).
    /// </summary>
    public class EstructuraVaciaException : InvalidOperationException
    {
        public EstructuraVaciaException(string nombreEstructura)
            : base($"La estructura '{nombreEstructura}' está vacía; no hay elementos que extraer.") { }
    }

    /// <summary>
    /// Se lanza cuando una estructura de capacidad fija ya no tiene espacio (desbordamiento / overflow).
    /// </summary>
    public class DesbordamientoException : InvalidOperationException
    {
        public int Capacidad { get; }

        public DesbordamientoException(string nombreEstructura, int capacidad)
            : base($"Desbordamiento en '{nombreEstructura}': se alcanzó la capacidad máxima de {capacidad} elementos.")
        {
            Capacidad = capacidad;
        }
    }

    /// <summary>
    /// Se lanza al insertar una clave que ya existe en una estructura de claves únicas (Tabla Hash, ABB).
    /// </summary>
    public class ClaveDuplicadaException : ArgumentException
    {
        public ClaveDuplicadaException(object clave)
            : base($"La clave '{clave}' ya existe en la estructura.") { }
    }
}
