using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Catálogo de pedidos con DOS índices sobre el número de guía:
    /// <list type="bullet">
    /// <item><b>Tabla Hash</b> → búsqueda exacta en O(1) promedio (rastreo de un envío).</item>
    /// <item><b>ABB (AVL)</b> → listado ordenado y consultas por rango en O(log n + k).</item>
    /// </list>
    /// Además conserva un arreglo en orden de llegada solo para comparar contra la búsqueda secuencial O(n).
    /// </summary>
    public class ServicioCatalogo : ICatalogoPedidos
    {
        private readonly TablaHash<string, Pedido> _indiceHash;
        private readonly ArbolBinarioBusqueda<string, Pedido> _indiceArbol;
        private readonly ArregloDinamico<Pedido> _registroSecuencial;

        public ServicioCatalogo(int capacidadInicial = 1024)
        {
            _indiceHash = new TablaHash<string, Pedido>(new FuncionHashFnv1a(), capacidadInicial);
            _indiceArbol = new ArbolBinarioBusqueda<string, Pedido>(StringComparer.Ordinal);
            _registroSecuencial = new ArregloDinamico<Pedido>(capacidadInicial);
        }

        public int Cantidad => _indiceHash.Cantidad;

        /// <summary>Acceso de solo lectura a los índices, para estadísticas y trazas en la interfaz.</summary>
        public TablaHash<string, Pedido> IndiceHash => _indiceHash;
        public ArbolBinarioBusqueda<string, Pedido> IndiceArbol => _indiceArbol;

        /// <exception cref="ClaveDuplicadaException">Si la guía ya está registrada.</exception>
        public void Registrar(Pedido pedido)
        {
            if (pedido == null) throw new ArgumentNullException(nameof(pedido));
            _indiceHash.Insertar(pedido.Id, pedido);          // lanza si está duplicada, antes de tocar el árbol
            _indiceArbol.Insertar(pedido.Id, pedido);
            _registroSecuencial.Agregar(pedido);
        }

        public bool BuscarPorGuia(string guia, out Pedido pedido) => _indiceHash.Buscar(guia, out pedido);

        public bool BuscarEnArbol(string guia, out Pedido pedido) => _indiceArbol.Buscar(guia, out pedido);

        public bool BuscarSecuencial(string guia, out Pedido pedido)
        {
            int i = _registroSecuencial.BuscarIndice(p => p.Id == guia);
            pedido = i >= 0 ? _registroSecuencial[i] : null!;
            return i >= 0;
        }

        public bool Eliminar(string guia)
        {
            if (!_indiceHash.Eliminar(guia)) return false;
            _indiceArbol.Eliminar(guia);
            _registroSecuencial.EliminarPrimero(p => p.Id == guia);
            return true;
        }

        public ArregloDinamico<Pedido> ListarOrdenados() => _indiceArbol.RecorrerInOrden();

        public ArregloDinamico<Pedido> BuscarRango(string guiaDesde, string guiaHasta) =>
            _indiceArbol.BuscarRango(guiaDesde, guiaHasta);

        /// <summary>Pedidos en orden de registro (copia), para ordenarlos por otros criterios.</summary>
        public Pedido[] TodosEnOrdenDeRegistro() => _registroSecuencial.ACopiaArreglo();
    }
}
