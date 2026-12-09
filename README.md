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
5. Pruebas: **Prueba > Ejecutar todas las pruebas**. Deben aprobarse las **112**. En GitHub, el flujo `.github/workflows/ci.yml` las corre en cada *push*.
6. Banco de pruebas en consola (opcional):
   ```
   dotnet run -c Release --project tools/Logistica.Benchmark
   ```
   Muestra el avance en vivo, imprime todas las tablas comparativas y genera `resultados/benchmark_completo.csv`.
   Opciones: `--sin-insercion` omite la Inserción O(n²).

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
├── config/                     ← logistica.config.json: datos fijos (límites, umbrales, tamaños del benchmark)
├── datos/                      ← escenario_demo.json y pedidos_con_errores.json (importación con duplicados e inválidos)
├── tests/Logistica.Pruebas     ← 112 pruebas MSTest (unitarias, integración, estrés)
├── tools/Logistica.Benchmark   ← banco de pruebas en consola
├── resultados/                 ← CSV y bitácora del banco de pruebas
└── docs/                       ← reporte, diagramas, guion del video y PROMPT_MAGIC_NUMBERS.md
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

Menú lateral **a la izquierda** (azul marino, con iconos y contadores), encabezado con **búsqueda global de guías** y área de trabajo en gris claro con tarjetas. Los números de todas las tablas se alinean a la derecha; los estados se muestran como insignias de color y los avisos como notificaciones emergentes que no bloquean el trabajo.

Atajos: **Ctrl+K** enfoca la búsqueda de guías y **Ctrl+1…8** cambia de módulo. El botón del escenario (parte inferior del menú) abre el tipo de buffer, reiniciar la demo y abrir/guardar escenarios JSON.

| Módulo | Qué demuestra |
|---|---|
| Resumen | Tablero de inicio: indicadores de pedidos, almacenes, flota y red; pedidos por estado, flota por almacén y actividad reciente |
| Pedidos y catálogo | Alta con almacén de origen, búsqueda por guía (Hash / ABB / secuencial), duplicados, selección múltiple, importar y exportar JSON |
| Almacén y despacho | Un almacén de trabajo (Centro Norte o Sur), solo vehículos *Disponibles* en ese origen, filtros por destino o ruta A→B, salida siempre con carga, estados y reubicación de vehículos |
| Seguimiento de flota | Dónde está cada camión y en qué parte de su ruta va (nodo por nodo), si puede hacer envíos según su estado (disponible, en ruta, en reparación) y desvío a un almacén elegido para recargar pedidos y reanudar la ruta; los camiones también se ven sobre el mapa |
| Red y rutas | Grafo editable: alta y baja de vértices y tramos con peso, unir islas, Dijkstra paso a paso, estado Fijado / No fijado |
| Ordenar lotes | Orden por peso, CP o urgencia; orden de paradas para una ruta A→D |
| Auditoría | Pila con selección múltiple, «deshacer hasta aquí» y exportación CSV/JSON |
| Banco de pruebas | Ejecución por partes con barra de progreso, tablas y gráficas en vivo, comparativas, tiempo contra espacio y ganadores |

## Reglas de negocio destacadas

- **Dos almacenes** (Centro Norte `ALM-01`, Centro Sur `ALM-02`), cada uno con su buffer, cola y flota.
- **Prioridad:** servicio Express antes que Estándar; dentro de cada uno, la *carga especial* (peso ≥ 30 kg o volumen ≥ 250,000 cm³) sale primero.
- **Límites:** peso ≤ 70 kg, lado ≤ 300 cm y volumen ≤ 1,500,000 cm³ por paquete; cada vehículo respeta su capacidad de peso **y** de volumen.
- **Carga por ruta:** al despachar A→D se cargan los paquetes cuyo destino está sobre el camino más corto (B, C o D) y el vehículo nunca sale vacío.
- **Vehículos:** estados `Disponible`, `EnRuta`, `EnReparacion`; cada uno sabe dónde está y la flota reporta cuántos hay y dónde.
- **Duplicados:** un paquete idéntico (mismo cliente, destino, medidas y servicio) se conserva una sola vez.
- **Datos fijos** en `config/logistica.config.json`; si el archivo falta se usan valores por omisión.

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
| QuickSort por peso | ≈ 25 ms (memoria auxiliar O(log n)) |
| MergeSort por peso | ≈ 28 ms, pero reserva ≈ 781 KB extra (O(n)) |
| Inserción por peso | ≈ 28 s |
| Búsqueda por guía (Tabla Hash) | 1.3 comparaciones por consulta |
| Búsqueda secuencial | ≈ 50,000 comparaciones por consulta (≈ 1,080 ms las 2,000 consultas) |
| Pruebas automatizadas | 112 / 112 aprobadas |

---
Empresa, clientes y red de distribución **ficticios**, creados para fines académicos.
