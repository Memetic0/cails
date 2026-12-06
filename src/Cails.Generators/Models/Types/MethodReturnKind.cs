namespace Cails.Generators.Models.Types;

internal enum MethodReturnKind
{
    Void = 0,
    SyncValue = 1,
    TaskVoid = 2,
    TaskValue = 3,
    ValueTaskVoid = 4,
    ValueTaskValue = 5,
    AsyncStream = 6,
}
