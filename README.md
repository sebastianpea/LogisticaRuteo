# Sistema de Gestión Logística y Ruteo Dinámico de Envíos

**Proyecto Integrador III**: Estructura de Datos (AED-1026) + Fundamentos de Sistemas de Información
Tecnológico Nacional de México · Ingeniería Informática · III semestre

**Equipo:** Sebastián (Integrante A: arquitectura y algoritmos de ruteo) · Nicolás Ponce Carmona (Integrante B: gestión de datos, despacho y calidad)

Aplicación de escritorio en **C# / .NET 8 / Windows Forms** para la empresa ficticia *Paquetería Cenzontle Logística*. Registra pedidos, los recibe en un buffer de almacén, los despacha por prioridad (express antes que estándar), los asigna a la flota según su capacidad, calcula la ruta óptima con **Dijkstra** y permite deshacer operaciones con una **pila de auditoría**.

> Todas las estructuras de datos están programadas **desde cero**: no se usa `List<T>`, `Queue<T>`, `Stack<T>`, `Dictionary<K,V>`, `PriorityQueue`, `SortedSet`, `Array.Sort` ni LINQ en el código del sistema. Los *usings* implícitos están desactivados para que cualquiera lo pueda verificar.

---

## Requisitos

| Componente | Versión |
|---|---|
| Sistema operativo | Windows 10/11 (64 bits) |
| IDE | Visual Studio 2022, carga de trabajo **Desarrollo de escritorio de .NET** |
| SDK | .NET 8 |

## Compilación y ejecución

1. Clonar: `git clone <url-del-repositorio>`
2. Abrir **`LogisticaRuteo.sln`** en Visual Studio 2022.
3. Compilar con **Ctrl + Mayús + B**. Visual Studio restaura solo los paquetes NuGet de MSTest.
4. Ejecutar con **F5**. El proyecto de inicio es `Logistica.UI`; si no lo es, clic derecho sobre él > *Establecer como proyecto de inicio*.
5. Pruebas: **Prueba > Ejecutar todas las pruebas**. Deben aprobarse las **62**.
6. Banco de pruebas en consola (opcional):
   ```
   dotnet run -c Release --project tools/Logistica.Benchmark
   ```
   Genera `resultados/ordenamientos.csv` y `resultados/busquedas.csv`.

> Las vistas de la interfaz están escritas en código (sin archivos `.Designer.cs`). Si Visual Studio intenta abrirlas en el diseñador, usa **F7** para ver el código.

## Arquitectura

```
LogisticaRuteo.sln
├── src/
│   ├── Logistica.Estructuras   ← estructuras de datos desde cero (no depende de nada)
│   │   ├── Comun/       ArregloDinamico, Nodos
│   │   ├── Lineales/    ListaEnlazada, Pila, ColaCircular (estática), ColaEnlazada (dinámica), ColaPrioridad (heap)
│   │   ├── NoLineales/  TablaHash + FuncionesHash (FNV-1a), ArbolBinarioBusqueda (AVL), GrafoPonderado
│   │   └── Excepciones/ EstructuraVacia, Desbordamiento, ClaveDuplicada
│   ├── Logistica.Algoritmos    ← Dijkstra, ReconstruccionRuta (recursiva), Ordenamientos, Busquedas
│   ├── Logistica.Dominio       ← TDA: Cliente, Paquete, Pedido, Vehiculo, Flota, NodoDistribucion, HojaDeRuta + interfaces
│   ├── Logistica.Servicios     ← SistemaLogistico (fachada), Catálogo, Despacho, Asignación, Ruteo, Auditoría, Banco de pruebas
│   └── Logistica.UI            ← Windows Forms (proyecto de inicio)
├── tests/Logistica.Pruebas     ← 62 pruebas MSTest (unitarias, integración, estrés)
├── tools/Logistica.Benchmark   ← banco de pruebas en consola
└── docs/                       ← reporte, diagramas, resultados y guion del video
```

Las dependencias van en un solo sentido: `UI → Servicios → (Dominio, Algoritmos) → Estructuras`.

## Estructuras y algoritmos

| Necesidad | Estructura / algoritmo | Complejidad |
|---|---|---|
| Buffer de recepción | `ColaCircular<T>` (estático) o `ColaEnlazada<T>` (dinámico) | O(1) |
| Despacho express > estándar | `ColaPrioridad<T>`: montículo binario estable | O(log n) |
| Auditoría y deshacer | `Pila<T>` + patrón Comando | O(1) |
| Rastreo por guía | `TablaHash<K,V>`: FNV-1a, encadenamiento y rehash con α > 0.75 | O(1) promedio |
| Listado ordenado / rangos | `ArbolBinarioBusqueda<K,V>` con balanceo AVL | O(log n) |
| Red de distribución | `GrafoPonderado<T>` con listas de adyacencia | O(V + E) de espacio |
| Ruta óptima | Dijkstra con la cola de prioridad propia | O((V + E) log V) |
| Hoja de ruta | Reconstrucción **recursiva** del camino + vecino más cercano | O(L) |
| Ordenar lotes | QuickSort de 3 vías, MergeSort, HeapSort, Inserción | O(n log n) / O(n²) |

## Módulos de la interfaz

| Pestaña | Qué demuestra |
|---|---|
| Pedidos y catálogo | Alta de pedidos, búsqueda por guía con Hash / ABB / secuencial (traza y tiempo), listado in-orden |
| Almacén y despacho | Buffer FIFO → cola de prioridad → asignación a la flota → hoja de ruta y entrega |
| Auditoría (pila) | La pila de operaciones y el botón Deshacer |
| Red y rutas (Dijkstra) | El grafo dibujado, la ruta resaltada, la traza paso a paso, el cierre de tramos y la matriz de adyacencia |
| Ordenar lotes | Ordenar hasta 200,000 paquetes por peso, CP o urgencia y comparar algoritmos |
| Banco de pruebas | Mediciones con 10k / 50k / 100k, gráficas y exportación a CSV |

## Responsabilidades por integrante

| Integrante A: Sebastián | Integrante B: Nicolás Ponce Carmona |
|---|---|
| Viabilidad, costo/beneficio, riesgos, Gantt | Requerimientos y casos de uso |
| Diagrama de clases y arquitectura | TDA de pedidos, clientes y paquetes |
| `GrafoPonderado`, `AlgoritmoDijkstra`, `ServicioRuteo` | `ColaPrioridad`, `Pila`, buffers, `ServicioDespacho`, `ServicioAuditoria` |
| `ServicioAsignacionCarga` (integración cola → flota) | `TablaHash`, `ArbolBinarioBusqueda`, `ServicioCatalogo` |
| `BancoPruebas`, gráficas, refactorización | `ReconstruccionRuta`, suite de pruebas |

Ver `docs/PLAN_COMMITS.md` para el orden de subida al repositorio.

## Resultados destacados (n = 100,000)

| Prueba | Resultado |
|---|---|
| QuickSort por peso | ≈ 20 ms |
| Inserción por peso | ≈ 27 s |
| Búsqueda por guía (Tabla Hash) | 1.3 comparaciones por consulta |
| Búsqueda secuencial | ≈ 50,000 comparaciones por consulta |
| Pruebas automatizadas | 62 / 62 aprobadas |

---
Empresa, clientes y red de distribución **ficticios**, creados para fines académicos.
