# ISO 8583

An ISO 8583 codec and a TCP echo server and client, written from scratch in .NET 10 to learn how card messages look byte by byte, and then compared with NetCore8583.

ISO 8583 is the message format banks, card networks and terminals use for card payments: an authorization request (`0100`) goes from the acquirer through a switch to the issuer, and the answer (`0110`) comes back with a response code. This lab reads and writes those messages, sends them over TCP, and checks the result against an established library.

> Status: done, in eight steps (L.1 to L.8), 18 to 25 December 2026. 255 tests.

## What a message looks like

The authorization request below is one of the messages taken apart by hand in the tests, 108 bytes in ASCII:

```
0100              MTI: an authorization request, ISO 8583:1987
7238000000C08000  primary bitmap: fields 2, 3, 4, 7, 11, 12, 13, 41, 42, 49
16                field 2, PAN: its length first (LLVAR)...
4111111111111111  ...then 16 digits
000000            field 3, processing code: a purchase
000000003000      field 4, amount in minor units: 30.00
1218143005        field 7, transmission time: 18 December, 14:30:05
000123            field 11, STAN
173005            field 12, local time
1218              field 13, local date
TERM0001          field 41, terminal
MARKET 42         field 42, merchant, padded with spaces to 15
949               field 49, currency: TRY
```

Logged, the same message reads `0100 2=411111******1111 3=000000 4=000000003000 ...`: the PAN is masked everywhere it is printed.

## Projects

| Project | What it holds |
|---|---|
| `src/Iso8583` | The codec: MTI, bitmaps (ASCII or binary), fixed and variable fields, the specification, the message. No dependencies |
| `src/Iso8583.Tcp` | Length-prefixed frames, the echo server and client, and what the server answers |
| `src/Iso8583.Echo` | A console program that runs either side |
| `tests/Iso8583.Tests` | 183 tests: hand-decoded messages, round trips, every broken input with the byte it breaks at |
| `tests/Iso8583.Tcp.Tests` | 36 tests over real sockets: split and stuck-together frames, timeouts, late answers |
| `tests/Iso8583.Comparison.Tests` | 36 tests against NetCore8583: the same bytes, and where the two part ways |

## Run it

```powershell
dotnet test
```

The echo server and client, in two terminals:

```powershell
dotnet run --project src/Iso8583.Echo -- server
dotnet run --project src/Iso8583.Echo -- client
```

```
Connected to 127.0.0.1:8583, ASCII bitmap.
14:55:16.108 -> 0800 7=1223115516 11=000001 70=301
14:55:16.126 <- 0810 7=1223115516 11=000001 39=00 70=301
```

Start both with `--binary` for a binary bitmap. Start only one side with it, and the first echo fails with a format error: the two sides must agree on the encoding before they talk.

## Decisions

Each choice that a reasonable engineer could have made differently is recorded in [docs/adr](docs/adr):

| ADR | Decision |
|---|---|
| [0001](docs/adr/0001-record-architecture-decisions.md) | Record architecture decisions |
| [0002](docs/adr/0002-ascii-fields-and-a-bitmap-in-ascii-or-binary.md) | ISO 8583:1987, fields in ASCII, the bitmap in ASCII or binary |
| [0003](docs/adr/0003-the-specification-is-data-bound-to-the-connection.md) | The specification is data, bound to the connection, never guessed |
| [0004](docs/adr/0004-strict-reading-with-one-exception-and-a-position.md) | Strict reading: one exception type, with the byte it broke at |
| [0005](docs/adr/0005-mask-the-pan-and-never-log-unreadable-bytes.md) | Mask the PAN, never log bytes that are not a message |
| [0006](docs/adr/0006-two-byte-length-prefix-frames.md) | Frames with a two-byte big-endian length prefix |
| [0007](docs/adr/0007-answer-a-broken-message-and-keep-the-connection.md) | Answer a broken message with 30 and keep the connection |
| [0008](docs/adr/0008-netcore8583-with-our-own-validation-for-cards.md) | For a cards module: NetCore8583, with validation of our own |

What the lab found is in [docs/report.md](docs/report.md).

## Out of scope

- BCD and EBCDIC fields. Real networks often send numbers in BCD; NetCore8583 does, and a test shows it.
- PIN blocks (field 52), MACs, key management: these need an HSM.
- EMV chip data (field 55).
- A real network's specification: BKM's, Visa's and Mastercard's are shared with members only. The lab uses a generic 1987 profile of 14 fields.
- Connection limits and idle timeouts on the echo server.

## Built with

.NET 10, xUnit v3, Shouldly. Warnings fail the build, and code style is checked in it. NetCore8583 2.5.1 is used by the comparison tests alone.

## License

[MIT](LICENSE)
