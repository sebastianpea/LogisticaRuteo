using System.Collections.Generic;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Historial de auditoría sobre una <see cref="Pila{T}"/>: cada operación importante se apila
    /// junto con la acción que la revierte. Deshacer = desapilar y ejecutar esa acción (LIFO),
    /// así siempre se revierte primero lo más reciente y el sistema vuelve a estados consistentes.
    /// </summary>
    public class ServicioAuditoria : IAuditoria
    {
        private readonly Pila<RegistroAuditoria> _pila;

        /// <param name="capacidadMaxima">0 = sin límite. Con límite, al llenarse se lanza DesbordamientoException.</param>
        public ServicioAuditoria(int capacidadMaxima = 0)
        {
            _pila = new Pila<RegistroAuditoria>(capacidadMaxima);
        }

        public int Cantidad => _pila.Cantidad;

        public void Registrar(RegistroAuditoria registro) => _pila.Apilar(registro);

        public RegistroAuditoria? DeshacerUltima()
        {
            if (!_pila.IntentarDesapilar(out var registro)) return null; // pila vacía: nada que deshacer
            registro.Deshacer();
            return registro;
        }

        public RegistroAuditoria? VerUltima() => _pila.EstaVacia ? null : _pila.Cima();

        public IEnumerable<RegistroAuditoria> Historial() => _pila;
    }
}
