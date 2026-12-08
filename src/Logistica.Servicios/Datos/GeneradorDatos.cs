using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>
    /// Datos de ejemplo de la empresa ficticia "Paquetería Cenzontle Logística":
    /// red de distribución, flota, clientes y pedidos aleatorios reproducibles (con semilla).
    /// </summary>
    public static class GeneradorDatos
    {
        /// <summary>Almacén Centro Norte (el predeterminado: de aquí salen los pedidos si no se indica otro).</summary>
        public const string IdAlmacenNorte = "ALM-01";
        /// <summary>Almacén Centro Sur.</summary>
        public const string IdAlmacenSur = "ALM-02";
        /// <summary>Alias del almacén predeterminado (se conserva por compatibilidad).</summary>
        public const string IdAlmacenCentral = IdAlmacenNorte;
        public const string IdNodoAislado = "D-15";

        private static readonly string[] Nombres =
        {
            "María López Hernández", "José Ramírez Torres", "Ana Sofía Méndez Ruiz", "Luis Fernando García Díaz",
            "Guadalupe Martínez Cruz", "Carlos Alberto Reyes Soto", "Fernanda Castillo Vega", "Miguel Ángel Flores Ortiz",
            "Daniela Morales Jiménez", "Jorge Luis Navarro Ríos", "Abarrotes La Esperanza", "Ferretería El Tornillo"
        };

        private static readonly string[] Descripciones =
        {
            "Documentos", "Ropa", "Electrónica", "Refacciones", "Libros", "Medicamentos", "Calzado",
            "Artículos de cocina", "Juguetes", "Herramienta", "Cosméticos", "Papelería"
        };

        /// <summary>Puntos de la red: 2 almacenes (Centro Norte y Centro Sur), 4 centros de acopio y 15 domicilios (uno sin acceso).</summary>
        public static ArregloDinamico<NodoDistribucion> CrearNodos()
        {
            var n = new ArregloDinamico<NodoDistribucion>(25);
            n.Agregar(new NodoDistribucion(IdAlmacenNorte, "Almacén Centro Norte", TipoNodo.AlmacenCentral, "80100", 500, 400));
            n.Agregar(new NodoDistribucion(IdAlmacenSur, "Almacén Centro Sur", TipoNodo.AlmacenCentral, "80600", 500, 620));
            n.Agregar(new NodoDistribucion("CA-NTE", "Centro de Acopio Norte", TipoNodo.CentroAcopio, "80200", 500, 180));
            n.Agregar(new NodoDistribucion("CA-SUR", "Centro de Acopio Sur", TipoNodo.CentroAcopio, "80300", 500, 820));
            n.Agregar(new NodoDistribucion("CA-OTE", "Centro de Acopio Oriente", TipoNodo.CentroAcopio, "80400", 840, 500));
            n.Agregar(new NodoDistribucion("CA-PTE", "Centro de Acopio Poniente", TipoNodo.CentroAcopio, "80500", 160, 500));
            n.Agregar(new NodoDistribucion("D-01", "Col. Las Flores", TipoNodo.Domicilio, "80210", 360, 90));
            n.Agregar(new NodoDistribucion("D-02", "Col. Del Valle", TipoNodo.Domicilio, "80220", 640, 100));
            n.Agregar(new NodoDistribucion("D-03", "Fracc. Jardines", TipoNodo.Domicilio, "80230", 420, 280));
            n.Agregar(new NodoDistribucion("D-04", "Col. Industrial", TipoNodo.Domicilio, "80410", 920, 380));
            n.Agregar(new NodoDistribucion("D-05", "Col. San José", TipoNodo.Domicilio, "80420", 930, 640));
            n.Agregar(new NodoDistribucion("D-06", "Barrio La Loma", TipoNodo.Domicilio, "80430", 720, 320));
            n.Agregar(new NodoDistribucion("D-07", "Col. Centro", TipoNodo.Domicilio, "80310", 380, 900));
            n.Agregar(new NodoDistribucion("D-08", "Fracc. Los Pinos", TipoNodo.Domicilio, "80320", 640, 920));
            n.Agregar(new NodoDistribucion("D-09", "Col. Moderna", TipoNodo.Domicilio, "80330", 600, 700));
            n.Agregar(new NodoDistribucion("D-10", "Col. Reforma", TipoNodo.Domicilio, "80510", 80, 340));
            n.Agregar(new NodoDistribucion("D-11", "Col. Lomas Altas", TipoNodo.Domicilio, "80520", 90, 680));
            n.Agregar(new NodoDistribucion("D-12", "Col. Santa Fe", TipoNodo.Domicilio, "80530", 300, 640));
            n.Agregar(new NodoDistribucion("D-13", "Col. Universidad", TipoNodo.Domicilio, "80240", 300, 330));
            n.Agregar(new NodoDistribucion("D-14", "Fracc. Arboledas", TipoNodo.Domicilio, "80340", 760, 800));
            n.Agregar(new NodoDistribucion(IdNodoAislado, "Rancho El Mirador (sin acceso)", TipoNodo.Domicilio, "80900", 960, 960));
            return n;
        }

        /// <summary>
        /// Tramos viales. La distancia se calcula con la distancia euclidiana del plano (1 unidad = 20 m)
        /// por un factor de rodeo que simula calles reales. D-15 queda sin conexiones a propósito (grafo no conexo).
        /// </summary>
        public static ArregloDinamico<ConexionVial> CrearConexiones(ArregloDinamico<NodoDistribucion> nodos)
        {
            string[,] tramos =
            {
                { "ALM-01", "CA-NTE" }, { "ALM-01", "CA-OTE" }, { "ALM-01", "CA-PTE" },
                { "ALM-01", "D-13" }, { "ALM-01", "D-06" }, { "ALM-01", "ALM-02" },
                { "ALM-02", "CA-SUR" }, { "ALM-02", "D-09" }, { "ALM-02", "D-12" }, { "ALM-02", "D-14" },
                { "CA-NTE", "D-01" }, { "CA-NTE", "D-02" }, { "CA-NTE", "D-03" }, { "CA-NTE", "D-06" },
                { "CA-OTE", "D-04" }, { "CA-OTE", "D-05" }, { "CA-OTE", "D-06" }, { "CA-OTE", "D-14" },
                { "CA-SUR", "D-07" }, { "CA-SUR", "D-08" }, { "CA-SUR", "D-09" }, { "CA-SUR", "D-14" },
                { "CA-PTE", "D-10" }, { "CA-PTE", "D-11" }, { "CA-PTE", "D-12" }, { "CA-PTE", "D-13" },
                { "D-01", "D-03" }, { "D-03", "D-13" }, { "D-02", "D-06" }, { "D-04", "D-06" }, { "D-05", "D-14" },
                { "D-08", "D-14" }, { "D-07", "D-12" }, { "D-11", "D-12" }, { "D-10", "D-13" }, { "D-09", "D-12" },
                { "D-09", "D-14" }
            };

            var conexiones = new ArregloDinamico<ConexionVial>(tramos.GetLength(0));
            for (int i = 0; i < tramos.GetLength(0); i++)
            {
                var a = BuscarNodo(nodos, tramos[i, 0]);
                var b = BuscarNodo(nodos, tramos[i, 1]);
                double dx = a.X - b.X, dy = a.Y - b.Y;
                double factorRodeo = 1.15 + (i % 4) * 0.08; // 1.15 – 1.39
                double km = Math.Round(Math.Sqrt(dx * dx + dy * dy) * 0.02 * factorRodeo, 1);
                conexiones.Agregar(new ConexionVial(a.Id, b.Id, km));
            }
            return conexiones;
        }

        public static Flota CrearFlota()
        {
            var flota = new Flota();
            // Centro Norte
            flota.Agregar(new Vehiculo("CZL-V01", "Van de reparto", 1200, IdAlmacenNorte));
            flota.Agregar(new Vehiculo("CZL-V02", "Van de reparto", 1200, IdAlmacenNorte));
            flota.Agregar(new Vehiculo("CZL-M01", "Motocicleta express", 25, IdAlmacenNorte));
            // Centro Sur
            flota.Agregar(new Vehiculo("CZL-C01", "Camión 3.5 t", 3500, IdAlmacenSur));
            flota.Agregar(new Vehiculo("CZL-V03", "Van de reparto", 1200, IdAlmacenSur));
            flota.Agregar(new Vehiculo("CZL-M02", "Motocicleta express", 25, IdAlmacenSur));
            return flota;
        }

        public static ArregloDinamico<Cliente> CrearClientes()
        {
            var clientes = new ArregloDinamico<Cliente>(Nombres.Length);
            for (int i = 0; i < Nombres.Length; i++)
            {
                string tel = "33" + (10000000 + i * 7919).ToString("D8");
                clientes.Agregar(new Cliente($"CLI-{i + 1:D3}", Nombres[i], tel, $"Calle {i + 1} #{100 + i * 3}", "80100"));
            }
            return clientes;
        }

        /// <summary>Domicilios con acceso (excluye el nodo aislado) para destinos aleatorios.</summary>
        public static ArregloDinamico<NodoDistribucion> DomiciliosConAcceso(ArregloDinamico<NodoDistribucion> nodos)
        {
            var salida = new ArregloDinamico<NodoDistribucion>();
            foreach (var n in nodos)
                if (n.Tipo == TipoNodo.Domicilio && n.Id != IdNodoAislado) salida.Agregar(n);
            return salida;
        }

        /// <summary>Datos aleatorios de un paquete (peso sesgado a paquetes ligeros, como en paquetería real).</summary>
        public static (double peso, double largo, double ancho, double alto, string descripcion) DatosPaqueteAleatorio(Random rnd)
        {
            double u = rnd.NextDouble();
            double peso = Math.Round(0.2 + Math.Pow(u, 2.5) * 39.8, 2); // 0.2 a 40 kg, la mayoría ligeros
            double largo = Math.Round(10 + rnd.NextDouble() * 90, 1);   // 10 a 100 cm
            double ancho = Math.Round(10 + rnd.NextDouble() * 60, 1);   // 10 a 70 cm
            double alto = Math.Round(5 + rnd.NextDouble() * 55, 1);     // 5 a 60 cm: algunas piezas rebasan el umbral voluminoso
            return (peso, largo, ancho, alto, Descripciones[rnd.Next(Descripciones.Length)]);
        }

        /// <summary>
        /// Genera n pedidos sueltos (sin registrarlos en el sistema) para el banco de pruebas masivo.
        /// </summary>
        public static Pedido[] GenerarPedidosMasivos(int n, int semilla) =>
            GenerarPedidosMasivosDinamico(n, semilla).ACopiaArreglo();

        /// <summary>
        /// Igual que <see cref="GenerarPedidosMasivos"/>, pero devuelve un <see cref="ArregloDinamico{T}"/> que crece por duplicación
        /// (memoria dinámica): el banco de pruebas lo usa para no reservar de golpe 100,000 posiciones.
        /// </summary>
        public static ArregloDinamico<Pedido> GenerarPedidosMasivosDinamico(int n, int semilla)
        {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
            var rnd = new Random(semilla);
            var nodos = CrearNodos();
            var destinos = DomiciliosConAcceso(nodos);
            var clientes = CrearClientes();
            var inicio = new DateTime(2026, 11, 2, 8, 0, 0);
            var pedidos = new ArregloDinamico<Pedido>();

            // Las guías se asignan en orden aleatorio para no favorecer a ningún algoritmo.
            var consecutivos = new int[n];
            for (int i = 0; i < n; i++) consecutivos[i] = i + 1;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                (consecutivos[i], consecutivos[j]) = (consecutivos[j], consecutivos[i]);
            }

            for (int i = 0; i < n; i++)
            {
                var destino = destinos[rnd.Next(destinos.Cantidad)];
                var d = DatosPaqueteAleatorio(rnd);
                // Código postal aleatorio de 5 dígitos para tener variedad al ordenar por CP
                string cp = (10000 + rnd.Next(89999)).ToString();
                string origen = rnd.NextDouble() < 0.5 ? IdAlmacenNorte : IdAlmacenSur;
                var paquete = new Paquete(GeneradorGuias.Formatear(consecutivos[i]), d.peso, d.largo, d.ancho, d.alto,
                                          d.descripcion, cp, destino.Id, origen);
                var servicio = rnd.NextDouble() < 0.3 ? TipoServicio.Express : TipoServicio.Estandar;
                pedidos.Agregar(new Pedido(clientes[rnd.Next(clientes.Cantidad)], paquete, servicio,
                                           inicio.AddSeconds(rnd.Next(0, DiasDeLaMuestra * SegundosPorDia))));
            }
            return pedidos;
        }

        private const int DiasDeLaMuestra = 30;
        private const int SegundosPorDia = 24 * 3600;

        private static NodoDistribucion BuscarNodo(ArregloDinamico<NodoDistribucion> nodos, string id)
        {
            int i = nodos.BuscarIndice(n => n.Id == id);
            if (i < 0) throw new ArgumentException($"El nodo {id} no existe.");
            return nodos[i];
        }
    }
}
