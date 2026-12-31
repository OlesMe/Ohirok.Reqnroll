using NUnit.Framework;

// Tests run at once.
[assembly: Parallelizable(ParallelScope.All)]
[assembly: LevelOfParallelism(8)]
