using System;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>Arista de la lista de adyacencia: a qué vértice llega y cuánto cuesta (km, minutos, etc.).</summary>
    public readonly struct AristaGrafo
    {
        public int Destino { get; }
        public double Peso { get; }

        public AristaGrafo(int destino, double peso)
        {
            Destino = destino;
            Peso = peso;
        }
    }

    /// <summary>
    /// Grafo ponderado representado con LISTAS DE ADYACENCIA. Modela la red logística:
    /// vértices = almacenes, centros de acopio y domicilios; aristas = tramos viales con su distancia.
    /// </summary>
    /// <remarks>
    /// <para><b>Por qué listas y no matriz:</b> una red vial es dispersa (cada punto conecta con pocos vecinos).
    /// La matriz ocupa O(V²) aunque casi todo sea cero; las listas ocupan O(V + E) y permiten
    /// recorrer los vecinos de un vértice en O(grado). Aun así se ofrece <see cref="ObtenerMatrizAdyacencia"/>
    /// para mostrarla en el reporte.</para>
    /// <para>Cada vértice se identifica con una cadena (Id) que se traduce a índice entero mediante
    /// una <see cref="TablaHash{TClave,TValor}"/> propia, en O(1) promedio.</para>
    /// <para>Complejidad: AgregarVertice O(1) amortizado · AgregarArista O(1) · Vecinos O(grado) ·
    /// EsConexo O(V + E) · Espacio O(V + E).</para>
    /// </remarks>
    public class GrafoPonderado<T>
    {
        private sealed class Vertice
        {
            public string Id;
            public T Dato;
            public ListaEnlazada<AristaGrafo> Adyacentes = new ListaEnlazada<AristaGrafo>();
            public Vertice(string id, T dato) { Id = id; Dato = dato; }
        }

        private readonly ArregloDinamico<Vertice> _vertices = new ArregloDinamico<Vertice>();
        private readonly TablaHash<string, int> _indicePorId = new TablaHash<string, int>(new FuncionHashFnv1a());

        /// <summary>true si las aristas son de un solo sentido.</summary>
        public bool EsDirigido { get; }
        public int CantidadVertices => _vertices.Cantidad;
        public int CantidadAristas { get; private set; }

        public GrafoPonderado(bool esDirigido = false)
        {
            EsDirigido = esDirigido;
        }

        /// <returns>Índice entero asignado al vértice.</returns>
        /// <exception cref="ClaveDuplicadaException">Si ya existe un vértice con ese Id.</exception>
        public int AgregarVertice(string id, T dato)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("El Id del vértice es obligatorio.", nameof(id));
            if (_indicePorId.Contiene(id)) throw new ClaveDuplicadaException(id);
            int indice = _vertices.Cantidad;
            _vertices.Agregar(new Vertice(id, dato));
            _indicePorId.Insertar(id, indice);
            return indice;
        }

        /// <summary>Conecta dos vértices. En un grafo no dirigido se agrega también la arista de regreso.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Si el peso es negativo (Dijkstra no admite pesos negativos).</exception>
        public void AgregarArista(int origen, int destino, double peso)
        {
            ValidarIndice(origen);
            ValidarIndice(destino);
            if (peso < 0 || double.IsNaN(peso) || double.IsInfinity(peso))
                throw new ArgumentOutOfRangeException(nameof(peso), "El peso debe ser un número finito no negativo.");
            if (origen == destino)
                throw new ArgumentException("No se permiten lazos (una arista de un vértice a sí mismo).");

            _vertices[origen].Adyacentes.AgregarAlFinal(new AristaGrafo(destino, peso));
            if (!EsDirigido) _vertices[destino].Adyacentes.AgregarAlFinal(new AristaGrafo(origen, peso));
            CantidadAristas++;
        }

        public void AgregarArista(string idOrigen, string idDestino, double peso) =>
            AgregarArista(ObtenerIndice(idOrigen), ObtenerIndice(idDestino), peso);

        /// <summary>Quita la conexión entre dos vértices (por ejemplo, un tramo cerrado por obras).</summary>
        public bool EliminarArista(int origen, int destino)
        {
            ValidarIndice(origen);
            ValidarIndice(destino);
            bool eliminada = _vertices[origen].Adyacentes.Eliminar(a => a.Destino == destino);
            if (eliminada && !EsDirigido) _vertices[destino].Adyacentes.Eliminar(a => a.Destino == origen);
            if (eliminada) CantidadAristas--;
            return eliminada;
        }

        public bool ExisteVertice(string id) => _indicePorId.Contiene(id);

        /// <exception cref="KeyNotFoundException">Si el Id no existe.</exception>
        public int ObtenerIndice(string id)
        {
            if (!_indicePorId.Buscar(id, out int indice))
                throw new KeyNotFoundException($"No existe el vértice '{id}' en la red.");
            return indice;
        }

        public string ObtenerId(int indice)
        {
            ValidarIndice(indice);
            return _vertices[indice].Id;
        }

        public T ObtenerDato(int indice)
        {
            ValidarIndice(indice);
            return _vertices[indice].Dato;
        }

        /// <summary>Vecinos del vértice con el peso de cada tramo.</summary>
        public IEnumerable<AristaGrafo> Vecinos(int indice)
        {
            ValidarIndice(indice);
            return _vertices[indice].Adyacentes;
        }

        public int Grado(int indice)
        {
            ValidarIndice(indice);
            return _vertices[indice].Adyacentes.Cantidad;
        }

        /// <summary>Peso de la arista origen→destino, o +∞ si no hay conexión directa.</summary>
        public double PesoEntre(int origen, int destino)
        {
            foreach (var a in Vecinos(origen))
                if (a.Destino == destino) return a.Peso;
            return double.PositiveInfinity;
        }

        /// <summary>
        /// Recorrido en anchura (BFS) con una cola propia: true si todos los vértices son alcanzables desde el 0.
        /// Un grafo no conexo significa que hay domicilios a los que no se puede llegar.
        /// </summary>
        public bool EsConexo()
        {
            if (CantidadVertices == 0) return true;
            return ContarAlcanzables(0) == CantidadVertices;
        }

        /// <summary>Cuántos vértices se alcanzan desde el origen dado (BFS).</summary>
        public int ContarAlcanzables(int origen)
        {
            ValidarIndice(origen);
            var visitado = new bool[CantidadVertices];
            var cola = new ColaEnlazada<int>();
            cola.Encolar(origen);
            visitado[origen] = true;
            int cuenta = 0;
            while (!cola.EstaVacio)
            {
                int v = cola.Desencolar();
                cuenta++;
                foreach (var a in _vertices[v].Adyacentes)
                {
                    if (visitado[a.Destino]) continue;
                    visitado[a.Destino] = true;
                    cola.Encolar(a.Destino);
                }
            }
            return cuenta;
        }

        /// <summary>
        /// Cuenta cuántas "islas" (componentes conexas) tiene la red: una red bien conectada tiene 1;
        /// la red de ejemplo tiene 2 porque D-15 no tiene tramos. Recorre con BFS desde cada vértice aún no visitado.
        /// </summary>
        /// <remarks>Complejidad O(V + E). Pensado para grafos no dirigidos (en uno dirigido cuenta las alcanzables hacia adelante).</remarks>
        public int ContarComponentesConexas()
        {
            EtiquetarComponentes(out int componentes);
            return componentes;
        }

        /// <summary>
        /// Asigna a cada vértice el número de su componente conexa (0, 1, 2…) con un BFS por componente.
        /// Sirve para dibujar las islas y para proponer qué vértices unir.
        /// </summary>
        /// <param name="cantidad">Cuántas componentes hay.</param>
        /// <returns>Arreglo paralelo a los índices de vértice con el número de componente de cada uno.</returns>
        public int[] EtiquetarComponentes(out int cantidad)
        {
            int n = CantidadVertices;
            var componente = new int[n];
            for (int i = 0; i < n; i++) componente[i] = -1;
            cantidad = 0;
            var cola = new ColaEnlazada<int>();

            for (int inicio = 0; inicio < n; inicio++)
            {
                if (componente[inicio] != -1) continue;       // ya pertenece a una isla anterior
                componente[inicio] = cantidad;
                cola.Encolar(inicio);
                while (!cola.EstaVacio)
                {
                    int v = cola.Desencolar();
                    foreach (var a in _vertices[v].Adyacentes)
                    {
                        if (componente[a.Destino] != -1) continue;
                        componente[a.Destino] = cantidad;
                        cola.Encolar(a.Destino);
                    }
                }
                cantidad++;
            }
            return componente;
        }

        /// <summary>true si existe una arista directa origen→destino.</summary>
        public bool ExisteArista(int origen, int destino)
        {
            ValidarIndice(origen);
            ValidarIndice(destino);
            foreach (var a in _vertices[origen].Adyacentes)
                if (a.Destino == destino) return true;
            return false;
        }

        /// <summary>Cambia el peso de una arista existente (en ambos sentidos si el grafo no es dirigido).</summary>
        /// <returns>false si la arista no existe.</returns>
        public bool ActualizarPeso(int origen, int destino, double peso)
        {
            ValidarIndice(origen);
            ValidarIndice(destino);
            if (peso < 0 || double.IsNaN(peso) || double.IsInfinity(peso))
                throw new ArgumentOutOfRangeException(nameof(peso), "El peso debe ser un número finito no negativo.");
            if (!ExisteArista(origen, destino)) return false;
            ReemplazarPeso(origen, destino, peso);
            if (!EsDirigido) ReemplazarPeso(destino, origen, peso);
            return true;
        }

        private void ReemplazarPeso(int desde, int hasta, double peso)
        {
            var lista = _vertices[desde].Adyacentes;
            lista.Eliminar(a => a.Destino == hasta);
            lista.AgregarAlFinal(new AristaGrafo(hasta, peso));
        }

        /// <summary>
        /// Da de baja un vértice y todas sus aristas. Los índices de los vértices posteriores bajan una posición,
        /// así que se corrigen todas las listas de adyacencia y el índice hash. Costo O(V + E).
        /// </summary>
        /// <exception cref="KeyNotFoundException">Si el Id no existe.</exception>
        public void EliminarVertice(string id) => EliminarVertice(ObtenerIndice(id));

        public void EliminarVertice(int indice)
        {
            ValidarIndice(indice);

            // 1) Aristas del propio vértice y aristas de otros que llegan a él
            int logicasEliminadas = _vertices[indice].Adyacentes.Cantidad;
            for (int v = 0; v < _vertices.Cantidad; v++)
            {
                if (v == indice) continue;
                while (_vertices[v].Adyacentes.Eliminar(a => a.Destino == indice))
                    if (EsDirigido) logicasEliminadas++;      // en no dirigido ya se contó con la lista del vértice
            }
            CantidadAristas -= logicasEliminadas;

            // 2) Quitar el vértice del arreglo dinámico
            _vertices.EliminarEn(indice);

            // 3) Los destinos mayores al eliminado se recorren una posición
            for (int v = 0; v < _vertices.Cantidad; v++)
            {
                var anterior = _vertices[v].Adyacentes;
                var nueva = new ListaEnlazada<AristaGrafo>();
                foreach (var a in anterior)
                    nueva.AgregarAlFinal(a.Destino > indice ? new AristaGrafo(a.Destino - 1, a.Peso) : a);
                _vertices[v].Adyacentes = nueva;
            }

            // 4) Reconstruir el índice Id → posición
            _indicePorId.Limpiar();
            for (int v = 0; v < _vertices.Cantidad; v++) _indicePorId.Insertar(_vertices[v].Id, v);
        }

        /// <summary>Convierte la lista de adyacencia a matriz (∞ = sin conexión). Espacio O(V²): solo para mostrar.</summary>
        public double[,] ObtenerMatrizAdyacencia()
        {
            int n = CantidadVertices;
            var matriz = new double[n, n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    matriz[i, j] = i == j ? 0 : double.PositiveInfinity;
            for (int i = 0; i < n; i++)
                foreach (var a in _vertices[i].Adyacentes)
                    matriz[i, a.Destino] = a.Peso;
            return matriz;
        }

        private void ValidarIndice(int indice)
        {
            if (indice < 0 || indice >= _vertices.Cantidad)
                throw new ArgumentOutOfRangeException(nameof(indice), $"El vértice {indice} no existe en el grafo.");
        }
    }
}
