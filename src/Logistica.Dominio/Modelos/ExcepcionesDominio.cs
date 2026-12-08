using System;

namespace Logistica.Dominio
{
    /// <summary>
    /// Se lanza al registrar un pedido idéntico a otro que sigue activo (mismo cliente, origen, destino, servicio y paquete).
    /// El sistema conserva solo el primero.
    /// </summary>
    public class PedidoDuplicadoException : InvalidOperationException
    {
        public string GuiaExistente { get; }

        public PedidoDuplicadoException(string guiaExistente)
            : base($"Ya existe un pedido idéntico activo (guía {guiaExistente}). Se conserva solo uno.")
        {
            GuiaExistente = guiaExistente;
        }
    }
}
