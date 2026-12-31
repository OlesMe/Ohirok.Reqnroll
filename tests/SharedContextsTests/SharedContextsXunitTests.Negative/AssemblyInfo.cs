#if XUNIT_V3_4
// Tests, not only test classes, run at once.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.All, MaxThreads = 8)]
#else
// Before 4.0 only the features run at once; the tests of one feature always run one after another.
[assembly: Xunit.CollectionBehavior(MaxParallelThreads = 8)]
#endif
