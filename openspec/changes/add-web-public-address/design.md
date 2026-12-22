# Design: add-web-public-address

## Context
- `CertificateStore` is made at start with `WebPaths.HostName()`, before any user exists; the variable has no effect once
  `/data/tls/yaar.pfx` is there.
- Inside the container `YAAR_WEB_PORT` is the listening port (8443). The port on the host is only in the Compose mapping, so
  the container cannot find out the public port by itself.
- `WebhookReceiver.Address` uses `request.Host`, the signing request takes the first name of the current certificate.
- Managers remember the certificate's fingerprint and ask again when it changes (decision 125).

## Goals / Non-Goals
**Goals:** one address, set once, changeable, used everywhere YAAR names itself.

**Non-Goals:** changing DNS, the port mapping or `.env` from the app; a reverse proxy; a path below the host name; refusing
requests that come by another name; invitation links (`add-web-invitation`).

## Decisions
- **D1 One value, one service.** Table `ServerSettings` (key, value), key `PublicAddress`, in `WebDb` and `SchemaUpgrade`. All
  readers go through `PublicAddress`, nobody reads `YAAR_WEB_HOSTNAME` or `request.Host` for a link any more. Alternative
  "only the environment variable" rejected: a change needs access to the host and would not lead to the certificate.
- **D2 Form of the value.** Origin only: `https://<host>[:<port>]`, lower case, without port 443. Input without scheme is
  completed with `https://`. Refused: `http`, path, query, user name, invalid host name, with "Enter the address as
  https://host:port.". An IP address and `localhost` are allowed; for `localhost` a hint says "This address works only on
  this computer."
- **D3 Suggestion.** Host from `YAAR_WEB_HOSTNAME` unless empty or `localhost`, else from the browser's address; port from
  the browser's address, because that port demonstrably works. The admin sees and confirms it. The `Host` header alone is
  never stored without a click.
- **D4 First start.** Account and address are saved with one click; a refused address creates no account. If the self-signed
  certificate does not cover the name, it is made again (D6) and the browser warns once more; the page says so before.
- **D5 Coverage.** `X509Certificate2.MatchesHostname` answers whether the certificate covers the host (wildcards and IP
  addresses included). No stored state "request open": the pages derive it from certificate and address.
- **D6 Change.** Saving a new host: a self-signed certificate is made again with the existing key, for the new host,
  `localhost` and `127.0.0.1`, and switched without a restart. A signed one stays and the browser warns at the new name until
  the new one is imported. Then redirect to Admin › Certificate with host name filled in. A change of the port alone touches
  no certificate.
- **D7 Import of a certificate that does not cover the address** is accepted with a warning, not refused: during a move IT may
  renew the old name first, and refusing would leave an expired certificate in use.
- **D8 Signing request.** An IP address goes into the request as IP name, not as DNS name.
- **D9 Not set (servers from before).** `PublicAddress` answers with the address of the current request and says that it is
  not set. Server admins see "Public address is not set." on Admin › Server with the suggestion of D3.
- **D10 No lockout.** The old address goes on answering as long as DNS and port lead to the container. The page offers "Open
  YAAR at the new address" so the admin tries it in the own browser; a check from inside the container would prove nothing.
- **D11 Audit log**: "changed the public address from <old> to <new>".

## Risks / Trade-offs
- [Address with a typing error] → suggestion from the browser, "Open YAAR at the new address", changeable at any time.
- [New self-signed certificate: managers and browsers ask again] → said on the page; only with a new host name.
- [Sign-in is per host name] → people sign in again at the new address; accounts stay.

## Migration
New table by `SchemaUpgrade`; no value is written. An older version ignores the table.
