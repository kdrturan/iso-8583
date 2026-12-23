using Iso8583;

namespace Iso8583.Tests;

public sealed class SpecificationTests
{
    [Fact]
    public void The_lab_reads_the_pan_as_up_to_19_digits() =>
        Specification.Lab1987[2].ShouldBe(new VariableField(FieldContent.Numeric, 2, 19));

    [Theory]
    [InlineData(4, FieldContent.Numeric, 12)]
    [InlineData(39, FieldContent.Alphanumeric, 2)]
    [InlineData(42, FieldContent.AlphanumericSpecial, 15)]
    [InlineData(70, FieldContent.Numeric, 3)]
    public void The_lab_knows_the_fixed_fields_it_uses(int field, FieldContent content, int length) =>
        Specification.Lab1987[field].ShouldBe(new FixedField(content, length));

    [Fact]
    public void A_field_the_specification_does_not_define_cannot_be_read()
    {
        Specification.Lab1987.Defines(43).ShouldBeFalse();
        Should.Throw<KeyNotFoundException>(() => Specification.Lab1987[43]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(65)]
    [InlineData(129)]
    public void Only_data_fields_can_be_defined(int field) =>
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new Specification(new Dictionary<int, FieldDefinition> { [field] = new FixedField(FieldContent.Numeric, 1) }));

    [Fact]
    public void The_bitmap_is_written_as_ascii_unless_the_specification_says_otherwise()
    {
        Specification.Lab1987.BitmapEncoding.ShouldBe(BitmapEncoding.Ascii);
        new Specification(new Dictionary<int, FieldDefinition>()).BitmapEncoding.ShouldBe(BitmapEncoding.Ascii);
    }

    [Fact]
    public void Another_bitmap_encoding_is_another_specification_with_the_same_fields()
    {
        var binary = Specification.Lab1987.WithBitmapEncoding(BitmapEncoding.Binary);

        binary.BitmapEncoding.ShouldBe(BitmapEncoding.Binary);
        binary[2].ShouldBe(Specification.Lab1987[2]);
        binary.Defines(43).ShouldBeFalse();
        Specification.Lab1987.BitmapEncoding.ShouldBe(BitmapEncoding.Ascii);
    }

    [Fact]
    public void Only_known_bitmap_encodings_are_taken()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Specification.Lab1987.WithBitmapEncoding((BitmapEncoding)2));
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new Specification(new Dictionary<int, FieldDefinition>(), (BitmapEncoding)(-1)));
    }

    [Fact]
    public void Changing_the_dictionary_afterwards_changes_nothing()
    {
        var fields = new Dictionary<int, FieldDefinition> { [3] = new FixedField(FieldContent.Numeric, 6) };
        var specification = new Specification(fields);

        fields[3] = new FixedField(FieldContent.Numeric, 8);

        specification[3].ShouldBe(new FixedField(FieldContent.Numeric, 6));
    }
}
