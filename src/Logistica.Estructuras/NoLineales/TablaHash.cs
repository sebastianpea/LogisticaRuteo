using System;
using System.Collections.Generic;

namespace Logistica.Estructuras
{
    /// <summary>
    /// Tabla de dispersión (hash) con resolución de colisiones por ENCADENAMIENTO SEPARADO:
    /// cada cubeta del arreglo es una lista enlazada con las entradas cuyas claves cayeron en ella.
    /// Indexa los números de guía para recuperar un pedido en tiempo O(1) promedio.
    /// </summary>
    /// <remarks>
    /// <para>Índice de cubeta = h(clave) mod capacidad.</para>
    /// <para>Factor de carga α = n / capacidad. Si α supera 0.75 se hace REHASH: se crea un arreglo
    /// del doble (+1, para que sea impar) y se reubican todas las entradas. Así la longitud promedio
    /// de las cadenas se mantiene constante.</para>
    /// <para>Complejidad: Insertar, Buscar, Eliminar O(1) promedio (O(1 + α)); peor caso O(n) si todas
    /// las claves colisionan. Rehash O(n), pero amortizado O(1) por inserción. Espacio O(n + m).</para>
    /// </remarks>
    public class TablaHash<TClave, TValor> where TClave : notnull
    {
        private sealed class Entrada
        {
            public TClave Clave;
            public TValor Valor;
            public Entrada(TClave clave, TValor valor) { Clave = clave; Valor = valor; }
        }

        private const double FactorCargaMaximo = 0.75;
        private ListaEnlazada<Entrada>?[] _cubetas;
        private readonly IFuncionHash<TClave> _funcionHash;
        private readonly IEqualityComparer<TClave> _igualdad = EqualityComparer<TClave>.Default;

        public int Cantidad { get; private set; }
        public int Capacidad => _cubetas.Length;
        public double FactorCarga => (double)Cantidad / _cubetas.Length;

        /// <summary>Número de inserciones que cayeron en una cubeta ya ocupada (estadística).</summary>
        public long Colisiones { get; private set; }

        /// <summary>Número de veces que se ha redimensionado la tabla.</summary>
        public int Rehashes { get; private set; }

        public TablaHash(IFuncionHash<TClave> funcionHash, int capacidadInicial = 17)
        {
            _funcionHash = funcionHash ?? throw new ArgumentNullException(nameof(funcionHash));
            if (capacidadInicial < 1) throw new ArgumentOutOfRangeException(nameof(capacidadInicial));
            _cubetas = new ListaEnlazada<Entrada>?[capacidadInicial];
        }

        /// <summary>Calcula la cubeta de una clave. Público para poder mostrar la traza en el reporte y la interfaz.</summary>
        public int CalcularIndice(TClave clave) => (int)(_funcionHash.Calcular(clave) % (uint)_cubetas.Length);

        /// <exception cref="ClaveDuplicadaException">Si la clave ya existe.</exception>
        public void Insertar(TClave clave, TValor valor)
        {
            if (clave == null) throw new ArgumentNullException(nameof(clave));
            if (Contiene(clave)) throw new ClaveDuplicadaException(clave);

            if ((double)(Cantidad + 1) / _cubetas.Length > FactorCargaMaximo)
                Rehash(_cubetas.Length * 2 + 1);

            InsertarSinValidar(clave, valor);
            Cantidad++;
        }

        /// <summary>Inserta o reemplaza el valor de la clave.</summary>
        public void InsertarOActualizar(TClave clave, TValor valor)
        {
            var cubeta = _cubetas[CalcularIndice(clave)];
            if (cubeta != null && cubeta.Buscar(e => _igualdad.Equals(e.Clave, clave), out var existente))
            {
                existente.Valor = valor;
                return;
            }
            Insertar(clave, valor);
        }

        public bool Buscar(TClave clave, out TValor valor)
        {
            var cubeta = _cubetas[CalcularIndice(clave)];
            if (cubeta != null && cubeta.Buscar(e => _igualdad.Equals(e.Clave, clave), out var entrada))
            {
                valor = entrada.Valor;
                return true;
            }
            valor = default!;
            return false;
        }

        /// <summary>
        /// Igual que <see cref="Buscar"/>, pero informa la cubeta consultada y cuántas comparaciones hicieron falta.
        /// Sirve para la traza del algoritmo en el reporte técnico.
        /// </summary>
        public bool BuscarConTraza(TClave clave, out TValor valor, out int indiceCubeta, out int comparaciones)
        {
            indiceCubeta = CalcularIndice(clave);
            comparaciones = 0;
            var cubeta = _cubetas[indiceCubeta];
            if (cubeta != null)
            {
                foreach (var entrada in cubeta)
                {
                    comparaciones++;
                    if (_igualdad.Equals(entrada.Clave, clave))
                    {
                        valor = entrada.Valor;
                        return true;
                    }
                }
            }
            valor = default!;
            return false;
        }

        public bool Contiene(TClave clave) => Buscar(clave, out _);

        public bool Eliminar(TClave clave)
        {
            int indice = CalcularIndice(clave);
            var cubeta = _cubetas[indice];
            if (cubeta == null || !cubeta.Eliminar(e => _igualdad.Equals(e.Clave, clave))) return false;
            if (cubeta.EstaVacia) _cubetas[indice] = null; // se libera la lista vacía
            Cantidad--;
            return true;
        }

        /// <summary>Longitud de la cadena más larga: indica qué tan bien reparte la función hash.</summary>
        public int LongitudMaximaCadena()
        {
            int max = 0;
            foreach (var cubeta in _cubetas)
                if (cubeta != null && cubeta.Cantidad > max) max = cubeta.Cantidad;
            return max;
        }

        public int CubetasOcupadas()
        {
            int ocupadas = 0;
            foreach (var cubeta in _cubetas) if (cubeta != null) ocupadas++;
            return ocupadas;
        }

        public IEnumerable<TClave> Claves()
        {
            foreach (var cubeta in _cubetas)
                if (cubeta != null)
                    foreach (var e in cubeta) yield return e.Clave;
        }

        public IEnumerable<TValor> Valores()
        {
            foreach (var cubeta in _cubetas)
                if (cubeta != null)
                    foreach (var e in cubeta) yield return e.Valor;
        }

        public void Limpiar()
        {
            for (int i = 0; i < _cubetas.Length; i++)
            {
                _cubetas[i]?.Limpiar();
                _cubetas[i] = null;
            }
            Cantidad = 0;
            Colisiones = 0;
        }

        private void InsertarSinValidar(TClave clave, TValor valor)
        {
            int indice = CalcularIndice(clave);
            var cubeta = _cubetas[indice];
            if (cubeta == null)
            {
                cubeta = new ListaEnlazada<Entrada>();
                _cubetas[indice] = cubeta;
            }
            else
            {
                Colisiones++;
            }
            cubeta.AgregarAlInicio(new Entrada(clave, valor));
        }

        private void Rehash(int nuevaCapacidad)
        {
            var anteriores = _cubetas;
            _cubetas = new ListaEnlazada<Entrada>?[nuevaCapacidad];
            Colisiones = 0;
            foreach (var cubeta in anteriores)
            {
                if (cubeta == null) continue;
                foreach (var e in cubeta) InsertarSinValidar(e.Clave, e.Valor);
                cubeta.Limpiar();
            }
            Rehashes++;
        }
    }
}
