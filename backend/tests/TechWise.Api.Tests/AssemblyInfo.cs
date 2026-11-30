using Xunit;

// These are integration tests that share one SQL Server LocalDB instance. Running collections in
// parallel starves LocalDB on a developer machine and can exceed the default 30-second command
// timeout even though each test passes in isolation. Serialising the assembly keeps the suite
// deterministic; pure unit tests remain fast.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
