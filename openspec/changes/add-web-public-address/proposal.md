# Proposal: add-web-public-address

**Status: planned.** First of two changes; `add-web-invitation` builds its links on this setting.

## Why
YAAR Web runs in a container and does not know the address people use: the host name is read from `YAAR_WEB_HOSTNAME` only
to make the first certificate, and the port on the host never reaches the container. The signing request asks for the host
name again, and the webhook address is taken from whatever address the admin happens to have open. Nothing can be changed
later in one place. Links that YAAR hands out need one address that is right.

## What Changes
- **One setting "Public address"** of the server, for example `https://yaar.example.local:8443`, kept in the database. The
  certificate, the signing request, the webhook addresses and later the invitation links all read it.
- **Asked at the first start**: the page "Create the first server admin" gets the field, filled in with
  `YAAR_WEB_HOSTNAME` and the port of the browser's address. The variable is only this suggestion, no second source.
- **Can be changed later** by server admins on Admin › Server. Saving leads to Admin › Certificate when the certificate does
  not cover the new name, with the signing request filled in: download, let IT sign, import, as at the first time.
- **Self-signed certificate**: made again at once for the new name, with the same key. A certificate signed by IT stays in
  use until the new one is imported; YAAR never replaces it by a self-signed one.
- **Certificate page** says whether the certificate covers the public address, and warns when an imported one does not.
- **Servers that run already** have no address yet: YAAR uses the address in the browser as today and tells server admins to
  set it.
- **After a change** the page names what has to be updated outside YAAR: DNS and port on the host, service hooks in Azure
  DevOps, the server address in the managers.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: public address as server setting, used by certificate, signing request and webhook addresses.

## Impact
- `src/Yaar.Web`: settings table in `Data/WebDb.cs` and `Data/SchemaUpgrade.cs`, new service `PublicAddress`,
  `CertificateStore` (self-signed again with the same key, coverage check, IP addresses in the signing request),
  `WebhookReceiver.Address`, `Pages/Setup.razor`, `Pages/Admin/ServerOverview.razor`, `Pages/Admin/Certificate.razor`,
  `Pages/Admin/ProjectSettings.razor`.
- `deploy/web/.env.example`: comment of `YAAR_WEB_HOSTNAME`. No new variable, Compose files unchanged.
- Screens: boards "Zugang · erster Start", "Server-Admin · Server und Last je Projekt" and "Server-Admin · Zertifikat
  (Signing-Request, Import)" of the design canvas "YAAR Web-Client – UI-Design"; no new screen (decision 65).
- Docs: manual chapter 16 ("Run the container", "First start", "Webhook", "Certificate").
