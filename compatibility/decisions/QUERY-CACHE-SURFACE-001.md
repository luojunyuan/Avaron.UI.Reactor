# QUERY-CACHE-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`QueryCache` 的公开构造、四个配置和计数属性、八个缓存操作、泛型读写入口及 `EntryChanged` 事件在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。

## 证据

- `review.query.cache` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.query.cache`。
- 任务的 15 条声明对应上游索引第 4464—4478 行。

## 限制

没有写入和读取缓存、驱动订阅计数、执行 TTL 过期、模式失效、调度回调、事件派发或并发清理。公开形状匹配不代表缓存时序、线程安全、取消或资源生命周期语义等价。
