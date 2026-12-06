namespace Cails.Generators.Models.Types;

internal enum StjTypeKind
{
    Scalar = 0,
    EnumNumeric = 1,
    EnumString = 2,
    NullableValue = 3,
    Collection = 4,
    StringDictionary = 5,
    Object = 6,
    PolymorphicUnion = 7,
}
