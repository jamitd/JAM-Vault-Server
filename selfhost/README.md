# Private pilot: setting up JAM Vault on one server

> [!CAUTION]
> Use made-up passwords only. **No real customer passwords may go in until a security review has passed and a backup
> has been restored successfully on a second server** (step 10). The review must cover the sign-in service (see
> [What you need](#what-you-need)).

These steps work with any hosting company. The example address is `vault.jamitd.co.uk`.

Lines marked **(guess)** are estimates or steps that have not been tried yet. [What has been tested](#what-has-been-tested)
has the details.

## What you need

| Item | Details |
|---|---|
| A server | Ubuntu Server 24.04 LTS, 64-bit Intel or AMD. ARM servers will not work, because Microsoft SQL Server does not run on them. |
| Size | 4 processors, 8 GB memory and 100 GB SSD **(guess)**. |
| Open ports | 80 and 443 to everyone. 22 (SSH) only to your own IP address. Nothing else. |
| Outgoing access | Ports 443 and 80, and your mail server's port, usually 587. |
| DNS | Access to the DNS settings for `jamitd.co.uk`. |
| Email | An SMTP account to send from: server name, port, username and password. |
| A trusted computer | Your own PC, for signing licences. It is **not** the server. |
| A second server | The same type, needed for a day or so to test a restore. |

One more thing has to be settled:

- **An outside security review must come before going live.** JAM Vault has its own sign-in service, and nobody outside
  has checked it yet. Until that review is done, use this setup for private testing only, with made-up data, and do not
  open it to customers.

## Step 1: create the server and point the address at it

1. In your hosting company's control panel, create a server with the details above. Choose **SSH key** sign-in if it is
   offered.
2. Find the **Firewall** or **Security group** page. Allow incoming ports 80 and 443 from anywhere, and port 22 from
   your own IP address only. Use this page rather than Ubuntu's own firewall (`ufw`), which Docker bypasses.
3. Copy the server's public IPv4 address.
4. Where the DNS for `jamitd.co.uk` is managed, open **DNS records** and select **Add record**. Enter:
   - Type: `A`
   - Name: `vault`
   - Value: the server's IPv4 address
5. Select **Save**. Wait a few minutes. On your PC, open **Start**, type `cmd`, press **Enter** and run
   `nslookup vault.jamitd.co.uk`. It must show the server's address before you carry on.

## Step 2: prepare the server

1. On your PC, open **Start**, type `terminal` and press **Enter**.
2. Connect with `ssh yourname@vault.jamitd.co.uk`. Use the username your hosting company gave you. If that is `root`,
   first create a normal user with `adduser jamvault` and `usermod -aG sudo jamvault`, then connect as `jamvault`.
3. Paste these lines and press **Enter**:

   ```bash
   sudo apt update && sudo apt upgrade -y
   sudo apt install -y docker.io docker-compose-v2 gnupg
   sudo usermod -aG docker "$USER"
   sudo mkdir -p /opt/jam-vault && sudo chown "$USER" /opt/jam-vault
   ```

4. Type `exit`, then connect again so that the Docker permission takes effect.

Anyone in the `docker` group has full control of the server, so give this user to nobody else.

## Step 3: approve a version and download it

GitHub builds and tests every version. A live server accepts only the ones you approve.

1. Open <https://github.com/jamitd/JAM-Vault-Server/actions/workflows/jam-approve.yml>. On the right, select **Run
   workflow**, then the green **Run workflow** button. Wait for a green tick, which takes about a minute.
2. On the server, paste this and press **Enter**:

   ```bash
   docker run --rm -v /var/run/docker.sock:/var/run/docker.sock -v jam-vault-updater-state:/state \
     -v /opt/jam-vault:/opt/jam-vault -e JAM_VAULT_MODE=live ghcr.io/jamitd/jam-vault:updater bootstrap
   docker exec jam-vault-updater jam-vault start
   cd /opt/jam-vault
   ```

It ends with `JAM Vault is downloaded`. From now on the updater runs by itself. See [Updates](#updates).

## Step 4: install

1. Run `./jam-vault.sh install`.
2. **Address of this server**: type `vault.jamitd.co.uk` and press **Enter**.
3. **Get a free Let's Encrypt certificate?**: type `y` and press **Enter**.
4. **Email address**: type an address that you read, and press **Enter**.
5. Wait for `Installation complete`.

The installer makes its own installation ID and never contacts Bitwarden. Everything private is now in
`/opt/jam-vault/bwdata`. Never copy that folder to GitHub or email it.

## Step 5: add your email settings

1. Run `nano /opt/jam-vault/bwdata/env/global.override.env`.
2. Change these lines, using your own values after each `=`:

   ```
   globalSettings__mail__replyToEmail=no-reply@jamitd.co.uk
   globalSettings__mail__smtp__host=smtp.example.com
   globalSettings__mail__smtp__port=587
   globalSettings__mail__smtp__ssl=false
   globalSettings__mail__smtp__username=your-username
   globalSettings__mail__smtp__password=your-password
   adminSettings__admins=you@jamitd.co.uk
   ```

   Keep `ssl=false` for port 587, which switches to encryption after connecting. Use `true` only for port 465.
3. Press **Ctrl+O**, **Enter**, then **Ctrl+X** to save and close.

## Step 6: start it

1. Run `./jam-vault.sh start`. The first start takes a few minutes while the database is created.
2. Run `./jam-vault.sh status`. Every line should say `healthy` or `Up`.
3. In a browser, open `https://vault.jamitd.co.uk` and select **Create account**. Make a test account.
4. Open `https://vault.jamitd.co.uk/admin`, type the address from `adminSettings__admins` and select **Continue**. Open
   the link in the email that arrives.
5. The first time, the page shows a QR code. Scan it with an authenticator app on your phone, such as Microsoft
   Authenticator, type the 6-digit code that the app shows and select **Finish**. From then on you need the app each
   time you sign in.
6. Copy the recovery code that appears, save it somewhere that is not your phone, and select **I have saved it**. It is
   shown once.
7. In the menu, select **System** and copy the **Installation Id**. You need it in step 8.

If you lose your phone, sign in as usual and select **I cannot use my app**. If you lose the recovery code too, run this
on the server. Everyone who uses the Admin page then sets up their app again at their next sign-in:

```
docker exec jam-vault-mssql bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C -b -Q "DELETE FROM [vault].[dbo].[AdminTwoStep]"'
```

## Step 7: create the licence certificate (once only)

JAM Vault accepts only licences signed with JAM's certificate. Do this on your **trusted computer**, not the server.

1. Open <https://dotnet.microsoft.com/download/dotnet/10.0>. Under **SDK**, select the **x64** installer for Windows, and
   run it.
2. Open <https://git-scm.com/downloads/win>, download the installer and run it, keeping the suggested options.
3. Open **Start**, type `terminal`, press **Enter**, and run:

   ```powershell
   git clone https://github.com/jamitd/JAM-Vault-Server
   cd JAM-Vault-Server
   dotnet run --project util/LicenseSigner -- create-certificate --out C:\JAM-Licensing
   ```

4. Type a new password of at least 14 characters, twice. Nothing shows while you type.
5. Save the password in your password manager. Copy `licensing.pfx` to two safe offline places, such as encrypted USB
   sticks.

| File | What it is | Where it goes |
|---|---|---|
| `licensing.pfx` | **Private.** Whoever has it and its password can make licences. If it is lost, every licence must be reissued. | Your trusted computer and offline copies. Never a server, GitHub or email. |
| `licensing.cer` | Public. Checks licences. | Every JAM Vault server. |

6. Send the public file to the server:

   ```powershell
   scp C:\JAM-Licensing\licensing.cer yourname@vault.jamitd.co.uk:/opt/jam-vault/bwdata/core/
   ```

7. On the server, run `./jam-vault.sh rebuild` and then `./jam-vault.sh start`.

## Step 8: sign and upload a licence

1. On the trusted computer, in the same folder, run this as one line with your own values:

   ```powershell
   dotnet run --project util/LicenseSigner -- sign-organization --certificate C:\JAM-Licensing\licensing.pfx --installation-id PASTE-ID-HERE --name "JAM Pilot" --email you@jamitd.co.uk --seats 10 --days 90 --out C:\JAM-Licensing\jam-pilot.json
   ```

2. In the web vault, sign in with the test account. Then open `https://vault.jamitd.co.uk/#/settings/add-plan` in the same
   tab. This page is not in the menus, because only JAM needs it.
3. Under **Licence file**, select **Choose File**, pick `jam-pilot.json`, then select **Submit**.

Each licence works on one installation only and lasts up to 366 days. To renew, sign a new one, then open
**Admin Console**, **Billing**, **Subscription**, and select **Update licence** **(guess: these buttons were read from the
code, not clicked)**. Single sign-on, SCIM, Secrets Manager and Key Connector are off, because that code is not part of
the open-source edition.

## Step 9: close registration and check for outside calls

1. Run `nano /opt/jam-vault/bwdata/env/global.override.env`, change `globalSettings__disableUserRegistration` to `true`,
   and save. Run `./jam-vault.sh start`. People you invite to an organisation, or add on the Admin page, can still join.
2. Check the server. Run the line below, use the web vault for ten minutes, then press **Ctrl+C**. It should print
   nothing after its first two lines.

   ```bash
   sudo apt install -y tcpdump
   sudo tcpdump -l -n -i any port 53 | grep -i bitwarden
   ```

3. Check the web app. In Chrome or Edge, press **F12**, select **Network**, type `bitwarden.` in **Filter** and reload
   the page. Requests to a `bitwarden.com` address mean the web app still needs changing.

The server still contacts some services that are not Bitwarden's: the websites in people's vaults, to fetch icons;
`api.pwnedpasswords.com`, when someone checks a password for leaks; and your mail server.

## Step 10: back up, and prove that it restores

**Make a backup**

1. On the server, run `mkdir -p ~/backups` and then `./jam-vault.sh backup ~/backups`.
2. Type a new passphrase when asked. Store it in your password manager. Without it the backup cannot be opened.
3. On your PC, copy the file off the server with `scp yourname@vault.jamitd.co.uk:backups/* .`

The backup holds the database, settings, keys and attachments. The server also saves its database every night in
`bwdata/mssql/backups`, but those files are on the same disk, so they do not protect you if the server is lost.

**Prove that it works**

1. Do steps 2 and 3 on the second server. Do **not** run `install`.
2. Copy the backup file there and run `./jam-vault.sh restore <file>`.
3. The certificate is not in the backup. For the test, make a temporary one:

   ```bash
   mkdir -p bwdata/letsencrypt/live/vault.jamitd.co.uk && cd bwdata/letsencrypt/live/vault.jamitd.co.uk
   openssl req -x509 -newkey rsa:2048 -nodes -days 30 -subj /CN=vault.jamitd.co.uk -keyout privkey.pem -out fullchain.pem
   cp fullchain.pem chain.pem && openssl dhparam -out dhparam.pem 2048
   cd /opt/jam-vault && ./jam-vault.sh start
   ```

   A message that no certificate was renewed is expected here.
4. On your PC, open **Start**, type `notepad`, right-click **Notepad** and select **Run as administrator**. Open
   `C:\Windows\System32\drivers\etc\hosts`, add a line with the second server's address, a space and
   `vault.jamitd.co.uk`, and save.
5. Open `https://vault.jamitd.co.uk`, accept the certificate warning, sign in and check that the test entries are there.
6. Remove the line from the `hosts` file, then delete the second server.

Write down the date and the result. Repeat this before any real passwords go in, and after each large update.

## Sign in with Microsoft (optional)

Lets staff of a business log in with their work Microsoft account. They still type their master password to unlock their
vault, because that is what keeps the contents private. Skip this and the server works without it.

### 1. Register JAM Vault with Microsoft (JAM does this once)

1. Open <https://entra.microsoft.com> and sign in with a JAM administrator account.
2. On the left, select **Entra ID**, then **App registrations**, then **New registration** at the top.
3. Name: `JAM Vault`. Supported account types: the option for **multiple Entra ID tenants** (any organisation), **without**
   personal Microsoft accounts.
4. Redirect URI: choose **Web** and enter `https://vault.jamitd.co.uk/identity/signin-microsoft`. Select **Register**.
5. On the left, select **Authentication**. Add a second web redirect URI,
   `https://vault.jamitd.co.uk/identity/sso/Approved`, and save.
6. Select **Token configuration**, then **Add optional claim**. Choose **ID**, tick `acct`, `email` and `xms_edov`, and
   select **Add**. **Do not skip this.** Without `acct` the server cannot tell staff from guests and refuses everyone. If
   `xms_edov` is not in the list, add it under **Manifest**, in `optionalClaims` > `idToken`.
7. Select **Certificates & secrets**, then **New client secret**. Copy the **Value** straight away. It is only shown once.
   Put its end date in your calendar: sign-ins stop on that day unless you replace it.
8. Select **Overview** and copy the **Application (client) ID**.
9. Optional, but customers see a warning without it: select **Branding & properties** and complete **Publisher
   verification**.

### 2. Tell the server

1. Run `nano /opt/jam-vault/bwdata/env/global.override.env` and add:

   ```text
   globalSettings__microsoftSso__clientId=the-application-id
   globalSettings__microsoftSso__clientSecret=the-secret-value
   ```

2. Press **Ctrl+O**, **Enter** and **Ctrl+X**, then run `./jam-vault.sh start`. The apps now show the **Sign in with
   Microsoft** button. It can take them up to an hour to notice. Until this step is done, nobody sees it.

Licences signed before this was added do not include it. Sign and upload a new one for those customers.

### 3. Turn it on for a business (an owner does this)

1. In the web vault, open **Admin Console**, then **Settings**, then **Sign in with Microsoft**.
2. Add the business's email domain, put the TXT record it shows in the domain's DNS, and select **Verify**.
3. Enter the business's Microsoft **Tenant ID**. It is on the **Overview** page at <https://entra.microsoft.com>.
4. Select **Approve in Microsoft** and accept with a Microsoft administrator account of that business.
5. Turn on **Allow sign in with Microsoft** and select **Save**.

Someone can sign in with Microsoft once they have a JAM Vault account on the verified domain and have accepted the
invitation. The first time, their Microsoft account is tied to their JAM Vault account. If the business recreates
someone's Microsoft account, that person logs in with their master password, opens the options next to the organisation's
name in their vault, selects **Unlink SSO**, and signs in with Microsoft again. Never hand a leaver's JAM Vault account to a
new person who gets the same address: remove the account and invite the new person.

Verifying a domain also turns on the **Single organization** policy. Anyone in the business who belongs to another JAM Vault
organisation, other than owners and admins, loses access to the business until they leave the other one.

## Connect the customer portal (optional)

Lets JAM's customer portal add businesses and their staff. Leave it off until the security review is done. The portal's
developers give you the values marked "from the portal".

1. On your own computer or the server, create the secret that events are signed with: run
   `echo "whsec_$(openssl rand -base64 32)"`. Give it to the portal's developers through a password manager, never by email.
2. Run `nano /opt/jam-vault/bwdata/env/global.override.env` and add:

   ```text
   globalSettings__partner__enabled=true
   globalSettings__partner__allowedIpAddresses=the-portal-server-address
   globalSettings__partner__publicKeys=the-public-key-from-the-portal
   globalSettings__partner__eventsUrl=https://the-events-address-from-the-portal
   globalSettings__partner__eventsSecret=the-secret-from-step-1
   ```

3. Press **Ctrl+O**, **Enter** and **Ctrl+X**, then run `./jam-vault.sh start`.

The portal makes its key pair with the two commands below. It keeps `portal-key.pem` to itself. The second command prints
the public key on one line, and that line is all JAM needs.

```bash
openssl ecparam -name prime256v1 -genkey -noout -out portal-key.pem
openssl ec -in portal-key.pem -pubout -outform DER | openssl base64 -A
```

To change the key, put the new one after the old one with a comma between them, run `./jam-vault.sh start`, wait until the
portal uses the new key, then take the old one out and run it again. To cut the portal off at once, set
`globalSettings__partner__enabled=false` and run `./jam-vault.sh start`.

## Delete old accounts (turn on when you go live)

JAM Vault promises to delete accounts that are no longer used. Nothing is deleted until you turn this on.

| What | When it is deleted | Emails before that |
|---|---|---|
| The locked work account of someone who has left | 90 days after it was locked | None |
| A business that has closed, with its work accounts | 90 days after it closed | 30 and 7 days before |
| An individual or family account that nobody pays for | 12 months after its 14 extra days | 60, 30 and 7 days before |

A business or a personal account is never deleted until 7 days after its last email. If it is already overdue when you
turn this on, the emails come first and the date moves back to fit them.

1. Check that JAM Vault can send email, and that you have a backup that restores.
2. Run `nano /opt/jam-vault/bwdata/env/global.override.env` and add this line:

   ```text
   globalSettings__accountDeletion__enabled=true
   ```

3. Press **Ctrl+O**, **Enter** and **Ctrl+X**, then run `./jam-vault.sh start`.

It then runs once an hour. To stop it, change `true` to `false` and do step 3 again. A deleted account can only come back
from a backup, so backups must also be thrown away on time.

## Looking after it

| Task | How |
|---|---|
| Renew the certificate | Run `./jam-vault.sh start` once a month. Let's Encrypt certificates last 90 days. JAM Vault is offline for a minute or two. |
| Update | See [Updates](#updates) |
| See errors | `docker logs jam-vault-identity`, or another name from `./jam-vault.sh status` |
| Stop | `./jam-vault.sh stop` |

### Updates

The server checks every night at 3 am and installs the newest version **you have approved**. Nothing else is ever installed.

1. Try the version on the test server or laptop first. It gets every version the night after it is made.
2. Open <https://github.com/jamitd/JAM-Vault-Server/actions/workflows/jam-approve.yml>, select **Run workflow** on the right,
   then the green **Run workflow** button. To approve an older one than the newest, type its version first.
3. Wait for the night, or install it now: open the Admin page, select **Server updates**, **Check for updates**, then
   **Install version ...**. JAM Vault is offline for a few minutes.

Before an update, the database and settings are saved in `/opt/jam-vault/backups/before-update`. If the new version does not
work, they are put back together with the old version, and the Admin page says so. These copies are on the same disk and are
not encrypted, so they do not replace the backups in step 10.

**Before going live**, make yourself the only one who can approve. On GitHub open **Settings**, **Environments**,
**live-server**, tick **Required reviewers**, add yourself and select **Save protection rules**. Turn on two-factor sign-in
for the GitHub account too: whoever controls it can publish and approve versions.

To see what the updater did, run `docker logs jam-vault-updater`. To build the images on the server instead, put
`JAM-Vault-Server` in `server` and `JAM-Vault-Clients` in `clients`, then use `./jam-vault.sh build` and
`./jam-vault.sh update ~/backups`.

**Sign-in limits.** Each IP address gets 10 sign-in attempts a minute. Everyone in one office usually shares an address,
so a group signing in together may see "too many requests" and need to wait a minute. If you put another proxy or a
service such as Cloudflare in front, set `real_ips` in `bwdata/config.yml` to its addresses and run `rebuild` and
`start`. Otherwise all visitors count as one.

**Phone notifications.** Live updates to phones went through Bitwarden's push service, so they are off. Phones update when
the app is opened or refreshed.

## What has been tested

Tested on a temporary machine, with made-up data:

- `install` with a self-signed certificate
- creating the database, then `backup` and `restore`, including reading a saved value back
- the API, sign-in and admin services running with the generated settings on a network with no internet access. They
  started, and made no attempt to reach an outside address during a one-minute watch
- the sign-in limit, and that a caller cannot dodge it with a false address header
- on GitHub, for every version: a new server starting with every service, an approved update, refusing a version that was not
  approved, and going back from a broken one with the database as it was
- signing licences, and that the server refuses one from another certificate or for another installation

Not tested yet:

- Sign in with Microsoft against the real Microsoft. The automated tests use a stand-in
- `build`, apart from the database image, and `install` with Let's Encrypt
- approving a version, and updating a server with a real address
- uploading a licence through the web vault, sending email, and the web, phone and desktop apps
