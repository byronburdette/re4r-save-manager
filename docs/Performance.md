# Performance checks

Build Release following the [test instructions](../README.md#build-and-test-on-windows). Run from the repository root with the game closed. These opt-in profiles use disposable files. Run them sequentially on an interactive Windows desktop without other tests running.

~~~powershell
$hostPath = 'tests/RE4RSaveManager.Tests/bin/Release/net11.0-windows/RE4RSaveManager.Tests.exe'
foreach ($profile in 100,1000,5000,10000,'fast','monitor') {
    & $hostPath benchmark $profile
    if ($LASTEXITCODE) { throw "Benchmark failed for $profile" }
}
~~~

## Gallery

Phase 5 measurements compare the prior build (27ec229 plus the benchmark harness) with the revised build on the same PC. Each cell gives before → after. Timings are milliseconds, memory is MiB. These observations are useful for investigating regressions and vary with machine load.

| Saves | Startup | Read list | Refresh | Search | Scroll jump | Managed heap | Working set |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 100 | 768 → 771 | 1.3 → 1.2 | 69 → 69 | 75 → 71 | 121 → 121 | 8.8 → 8.9 | 146 → 147 |
| 1,000 | 784 → 919 | 12.8 → 11.2 | 107 → 73 | 92 → 83 | 128 → 139 | 10.8 → 10.8 | 156 → 149 |
| 5,000 | 940 → 962 | 71.8 → 71.0 | 249 → 146 | 102 → 80 | 169 → 158 | 19.5 → 19.5 | 164 → 169 |
| 10,000 | 1,138 → 1,019 | 150.4 → 159.6 | 403 → 209 | 124 → 91 | 164 → 156 | 31.1 → 30.5 | 184 → 182 |

Each size starts a new process. The fixture uses unique 4,796-byte buffers, two recurring menu descriptions, ten campaign IDs, annotations on one quarter of rows and no game artwork. Startup starts after fixture creation and includes WPF application creation, opening SQLite, constructing the transparent 1200 × 800 window and draining the dispatcher to application idle. It excludes the installed launcher, game scanning, observer and updates. The file cache is warm.

Read list and refresh are medians of five operations. Read list includes uncached menu parsing. Refresh changes one favorite, queries the complete gallery and updates WPF. Search alternates a two-term query and clearing it ten times. Scroll uses 21 jumps across the virtualized grid. Repeated timings report the middle sorted sample (upper middle for search) through dispatcher idle. They include layout and queued work and do not measure presented frames. Memory is sampled after forced managed collection.

Reusing parsed native rows and unchanged cards cut large refresh times. Skipping unused filter values and avoiding repeated string splits reduced search work. Full SQL reads remain a cost. Keeping the complete metadata result preserves cross-save inference and available filter choices. Revisit paging if larger or more varied libraries make this a bottleneck. A trial with a quarter-page virtualization cache gave 159 ms per large jump at 10,000 saves, similar to the default 156 ms. Keep the default. Smaller startup and scroll results varied in both directions.

## Monitor

The monitor profile uses the production watcher in isolation with 21 generated slot files, two seconds of warmup, ten seconds idle and ten seconds of simulated play at one overwrite per second. It checks that all ten versions arrived. The fast profile keeps active polling throughout. Both use the same active cadence. Process CPU includes the synthetic writer. Windows process I/O counters include operations beyond disk access. Other operations include metadata requests. These short intervals exclude the scheduled 30-second content check.

Control runs on the revised build in fast, adaptive, adaptive, fast order gave these observations per ten seconds.

| Profile | Idle CPU ms | Idle other I/O | Active CPU ms | Active other I/O |
| --- | ---: | ---: | ---: | ---: |
| Fast | 109.4 | 3,810 | 203.1 | 4,414 |
| Adaptive | 78.1 | 530 | 250.0 | 4,414 |
| Adaptive | 93.8 | 530 | 250.0 | 4,498 |
| Fast | 140.6 | 3,683 | 203.1 | 4,318 |

Idle reads and writes were zero in every run. Adaptive polling reduced other idle operations by about 86%. Active runs had 44–48 reads and 154 writes and captured every overwrite. Adaptive runs used about 47 ms more CPU over ten seconds of simulated activity despite identical active intervals. The short samples do not establish a cause. Retain immediate notifications and active polling. Measure the full manager during real gameplay before drawing conclusions about gameplay impact.

## Live Phase 5 check

The temporary Release build used a verified library copy and observer 1.1.1 with diagnostics off. One-second process samples covered two RE4R launches, including menu browsing and gameplay. The installed manager and its observer were restored after the test. CPU is the manager's process time divided by elapsed time, expressed as a percentage of one logical processor. The closed interval excludes the first 30 samples after manager startup. Each game interval spans the first through last observed sample of that game process.

| Interval | Seconds | CPU | Read operations/s | Other I/O/s | Read MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| Before launch | 63.5 | 1.33% | 2.2 | 91 | 107.2 |
| First launch | 324.1 | 1.91% | 116.2 | 556 | 538.2 |
| Second launch | 87.7 | 1.71% | 368.7 | 552 | 262.3 |

Manager working set ranged from 172–191 MiB and 198–212 MiB respectively. No manager write operations were recorded within either launch interval. No new save versions were created. Both sessions include startup and menu work. The shorter repeat session had proportionally more read operations. The counters do not identify individual paths or physical disk traffic. Repeated roughly 35.8 MiB read bursts every 30 seconds are consistent with two full reads of the monitored files (35.6 MiB for this set). Keep the fallback content checks. These measurements cover the manager only and cannot establish frame-rate impact or native object retention.
