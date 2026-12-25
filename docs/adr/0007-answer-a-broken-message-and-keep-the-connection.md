# 0007. Answer a broken message with 30, and keep the connection open

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

Connections between payment systems are few and long-lived, and many transactions share one. Closing a connection drops every transaction waiting on it: each times out, and each may need a reversal (`0400`).

## Decision

- A frame whose message cannot be read gets a response with code 30 (format error) when its MTI expects one, and the connection stays open: the frame said where the message ended.
- An echo test (`0800`, field 70 = `301`) is approved with 00. Any other request is refused with 12: the lab's server authorizes nothing.
- A frame cut short closes the connection: where the next message starts is no longer known.
- An unexpected exception closes that one connection and is logged as a bug; the server keeps serving the others.
- The client matches a response to its request by the STAN (field 11) and passes over late answers. After a timeout it closes the connection, since half a response may still be on its way.

## Alternatives considered

- **Close the connection on any error:** simple, and one bad message drops every transaction on the connection.

## Consequences

- What to answer is decided apart from the socket (`EchoResponder`) and tested without one.
- An exception type the server does not expect closes the connection instead of answering 30. A library that throws other types for broken input, as NetCore8583 does for a message type it has no parse map for, would need them caught too.
