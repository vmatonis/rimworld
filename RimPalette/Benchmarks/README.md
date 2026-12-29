# Search benchmark

Run `dotnet run --project Benchmarks -c Release` from the `RimPalette/` directory with the .NET 10 SDK. No game installation is required.

The benchmark generates 10,000 deterministic commands across all eight prefixes. Cold indexing starts with existing source records and includes document normalization, numeric field copies, and index construction. The warm measurement includes query parsing, filtering, ranking with 100 history entries and 10 favorites, and sorting all matches. Each query runs 12 times to warm up and 100 more times for measurement. The combined row pools all 1,500 recorded calls. Percentiles use nearest ranks. Byte counts measure managed allocations on the calling thread and are rounded down to whole bytes per call.

This isolates the search library. Provider discovery, map indexing, highlighting, and drawing the window require separate measurements in a running colony.

## 1.0.1 Release run on macOS 26.4 arm64 with .NET 10.0.16

Cold normalization and indexing took **32.659 ms** and allocated **9,652,320 bytes**. The warm p99 was **3.524 ms**, below the 16 ms search target on this machine. The same workload measured 2.421 ms at p99 for 1.0.0. Timings vary with hardware and concurrent activity. The synthetic power conduit label has no explicit `pwc` alias, so that query exercises the fallback pass.

| Query | Hits | Median ms | p95 ms | p99 ms | Bytes per call |
| --- | ---: | ---: | ---: | ---: | ---: |
| `solgen` | 157 | 0.292 | 0.365 | 0.758 | 472 |
| `pwc` | 157 | 0.840 | 1.137 | 1.715 | 456 |
| `rbench` | 156 | 0.248 | 0.390 | 0.545 | 472 |
| `geoth` | 156 | 0.256 | 0.365 | 0.565 | 464 |
| `@ shooting >= 12` | 531 | 0.137 | 0.175 | 0.349 | 480 |
| `# steel` | 209 | 0.111 | 0.177 | 0.271 | 496 |
| `! power` | 250 | 0.093 | 0.114 | 0.195 | 496 |
| `/ research` | 250 | 0.083 | 0.094 | 0.159 | 512 |
| `@ best shooter` | 1,250 | 0.230 | 0.292 | 0.401 | 328 |
| `+ cook` | 313 | 0.122 | 0.176 | 0.447 | 488 |
| `. draft` | 313 | 0.089 | 0.113 | 0.227 | 496 |
| `? electric` | 313 | 0.115 | 0.139 | 0.359 | 512 |
| `# steel > 100` | 167 | 0.113 | 0.209 | 0.429 | 672 |
| `s` | 10,000 | 2.904 | 3.850 | 5.272 | 448 |
| Empty | 10,000 | 2.589 | 3.671 | 4.462 | 200 |
| **All queries** | varies | 0.151 | 2.870 | 3.524 | 466 |
