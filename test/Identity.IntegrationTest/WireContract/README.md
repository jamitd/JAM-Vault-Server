# Sign-in wire contract

`sign-in-wire-contract.json` holds what the sign-in endpoints answer in 99 situations. It was first recorded from the
sign-in service this server used before OpenIddict. `SignInWireContractTests` compares every answer with it.

The replacement answers the token endpoint in the same way in every situation but the first one below. These are the
deliberate differences. None of them is something the apps do or read.

| Situation | Before | Now | Why |
| --- | --- | --- | --- |
| Token request with the device code grant | 400 `unauthorized_client` | 400 `unsupported_grant_type` | No client could use that grant. It no longer exists here. |
| `deviceauthorization` and `ciba` endpoints | 400 | 404 | No client could use them. They no longer exist here. |
| Refused authorization request | Redirect to `/home/error`, a page that does not exist | 400 with a line of text | The browser stays on this server in both cases. |
| Redirects of the authorize endpoint | 303, `Cache-Control: no-store, no-cache, max-age=0` | 302, `Cache-Control: no-store` | Browsers treat both the same for a GET request. |
| Redirect to the login page | Absolute address | Path only | The browser resolves it to the same address. |
| `prompt=none` without a login | `#_` after the address | `iss` parameter, as on success | RFC 9207 asks for `iss` on errors too. |
| `Content-Type` of the signing keys | A space before `charset` | No space | Same meaning. |

The configuration document (`openid-configuration.json`) lists less than before, because it names only what this server
supports.

To record a new contract, set `RECORD_SIGN_IN_WIRE_CONTRACT` to the full path of the file to write, run the test, and
review the diff.
