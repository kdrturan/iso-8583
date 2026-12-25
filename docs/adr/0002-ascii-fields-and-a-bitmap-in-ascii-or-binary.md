# 0002. Read ISO 8583:1987 with fields in ASCII, and the bitmap in ASCII or binary

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

ISO 8583 fixes the structure of a message (MTI, bitmap, fields) and leaves the encoding to each network. The MTI, the bitmap and the numeric fields may be written in ASCII, in binary, in BCD (two digits a byte) or in EBCDIC, and real networks mix them: a BCD MTI, a binary bitmap, text in ASCII.

The 1987 version (`0xxx`) is still the most used, and most sources describe it.

## Decision

The codec reads and writes ISO 8583:1987. The MTI and every field are ASCII. The bitmap is ASCII (16 hex characters a half) or binary (8 bytes a half, big-endian), chosen in the specification:

```csharp
Specification.Lab1987.WithBitmapEncoding(BitmapEncoding.Binary)
```

Messages of another version are refused with a format error, not misread.

## Alternatives considered

- **Binary from the start:** realistic, but a hex dump is hard to read while the format itself is still being learned.
- **BCD as well:** the most realistic, and it doubles the lab. It is left for a cards module ([0008](0008-netcore8583-with-our-own-validation-for-cards.md)).

## Consequences

- An ASCII message can be read with the eye; every test message is written out and commented field by field.
- Adding the binary bitmap changed the bitmap and five lines of the message: the encoding is one setting, not spread through the code. The other encodings would be added the same way.
- The same message with a binary bitmap is 8 bytes shorter for each bitmap half.
