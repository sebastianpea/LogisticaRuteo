using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Módulo de almacén: recepción FIFO en un buffer y despacho priorizado con un montículo binario.
    /// </summary>
    /// <remarks>
    /// <para>Flujo: el pedido llega al <b>buffer de recepción</b> (cola FIFO, estático o dinámico) →
    /// al procesar el buffer pasa a la <b>cola de prioridad</b> (Express antes que Estándar; a igual servicio, el más antiguo).</para>
    /// <para>Cancelaciones con <b>eliminación perezosa</b>: un montículo no permite quitar un elemento del medio en O(log n)
    /// sin índices extra, así que un pedido cancelado se deja en la estructura y se descarta cuando llega al frente.</para>
    /// <para>Dos tablas hash propias registran qué guías están físicamente en el buffer y en la cola, para que
    /// al deshacer una operación no se dupliquen entradas.</para>
    /// </remarks>
    public class ServicioDespacho : IDespacho
    {
        private readonly IBufferRecepcion<Pedido> _buffer;
        private readonly ColaPrioridad<Pedido> _cola = new ColaPrioridad<Pedido>(Pedido.CompararPorPrioridad);
        private readonly TablaHash<string, bool> _enBuffer = new TablaHash<string, bool>(new FuncionHashFnv1a());
        private readonly TablaHash<string, bool> _enCola = new TablaHash<string, bool>(new FuncionHashFnv1a());

        public ServicioDespacho(IBufferRecepcion<Pedido> buffer)
        {
            _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
        }

        public IBufferRecepcion<Pedido> Buffer => _buffer;
        public bool BufferLleno => _buffer.EstaLleno;

        public int EnBuffer
        {
            get
            {
                int n = 0;
                foreach (var p in _buffer) if (p.Estado == EstadoPedido.Recibido) n++;
                return n;
            }
        }

        public int EnAlmacen
        {
            get
            {
                int n = 0;
                foreach (var p in _cola.RecorrerMonticulo()) if (p.Estado == EstadoPedido.EnAlmacen) n++;
                return n;
            }
        }

        /// <exception cref="DesbordamientoException">Si el buffer es estático y está lleno.</exception>
        public void RecibirPedido(Pedido pedido)
        {
            if (pedido == null) throw new ArgumentNullException(nameof(pedido));
            if (pedido.Estado != EstadoPedido.Recibido)
                throw new InvalidOperationException($"Solo se reciben pedidos en estado Recibido ({pedido.Id} está {pedido.Estado}).");
            _buffer.Encolar(pedido);
            _enBuffer.InsertarOActualizar(pedido.Id, true);
        }

        public int ProcesarBuffer()
        {
            int movidos = 0;
            while (!_buffer.EstaVacio)
            {
                var pedido = _buffer.Desencolar();
                _enBuffer.Eliminar(pedido.Id);
                if (pedido.Estado != EstadoPedido.Recibido) continue; // cancelado mientras esperaba: se descarta
                pedido.CambiarEstado(EstadoPedido.EnAlmacen);
                EncolarEnAlmacen(pedido);
                movidos++;
            }
            return movidos;
        }

        public Pedido? VerSiguiente()
        {
            DescartarObsoletosDelFrente();
            return _cola.EstaVacia ? null : _cola.VerFrente();
        }

        /// <exception cref="EstructuraVaciaException">Si no hay pedidos en almacén.</exception>
        public Pedido TomarSiguiente()
        {
            DescartarObsoletosDelFrente();
            var pedido = _cola.Desencolar();
            _enCola.Eliminar(pedido.Id);
            return pedido;
        }

        public void Reingresar(Pedido pedido)
        {
            if (pedido.Estado == EstadoPedido.Recibido && !_enBuffer.Contiene(pedido.Id))
            {
                _buffer.Encolar(pedido);
                _enBuffer.InsertarOActualizar(pedido.Id, true);
            }
            else if (pedido.Estado == EstadoPedido.EnAlmacen && !_enCola.Contiene(pedido.Id))
            {
                EncolarEnAlmacen(pedido);
            }
        }

        public Pedido[] ColaEnOrdenDeSalida() => FiltrarPorEstado(_cola.ObtenerEnOrdenDeSalida(), EstadoPedido.EnAlmacen);

        public Pedido[] ContenidoBuffer()
        {
            var todos = new ArregloDinamico<Pedido>();
            foreach (var p in _buffer) todos.Agregar(p);
            return FiltrarPorEstado(todos.ACopiaArreglo(), EstadoPedido.Recibido);
        }

        private void EncolarEnAlmacen(Pedido pedido)
        {
            _cola.Encolar(pedido);
            _enCola.InsertarOActualizar(pedido.Id, true);
        }

        private void DescartarObsoletosDelFrente()
        {
            while (!_cola.EstaVacia && _cola.VerFrente().Estado != EstadoPedido.EnAlmacen)
                _enCola.Eliminar(_cola.Desencolar().Id);
        }

        private static Pedido[] FiltrarPorEstado(Pedido[] pedidos, EstadoPedido estado)
        {
            var salida = new ArregloDinamico<Pedido>(Math.Max(1, pedidos.Length));
            foreach (var p in pedidos) if (p.Estado == estado) salida.Agregar(p);
            return salida.ACopiaArreglo();
        }
    }
}
