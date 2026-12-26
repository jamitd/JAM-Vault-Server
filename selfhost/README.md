# Private pilot: setting up JAM Vault on one server

> [!CAUTION]
> Use made-up passwords only. **No real customer passwords may go in until a security review has passed and a backup
> has been restored successfully on a second server** (step 10). The server must also not go live until its sign-in software has been
> replaced (see [What you need](#what-you-need)).

These steps work with any hosting company. The example address is `vault.jamitd.co.uk`.

Lines marked **(guess)** are estimates or steps that have not been tried yet. [What has been tested](#what-has-been-tested)
has the details.

## What you need

| Item | Details |
|---|---|
| A server | Ubuntu Server 24.04 LTS, 64-bit Intel or AMD. ARM servers will not work, because Microsoft SQL Server does not run on them. |
| Size | 4 processors, 16 GB memory and 100 GB SSD **(guess)**. Building the web app uses the most memory. Running a small pilot needs less. |
| Open ports | 80 and 443 to everyone. 22 (SSH) only to your own IP address. Nothing else. |
| Outgoing access | Ports 443 and 80 while building, and your mail server's port, usually 587. |
| DNS | Access to the DNS settings for `jamitd.co.uk`. |
| Email | An SMTP account to send from: server name, port, username and password. |
| A trusted computer | Your own PC, for signing licences. It is **not** the server. |
| A second server | The same type, needed for a day or so to test a restore. |

Two more things have to be settled before you start:

- **The open-source-only change must be merged first.** Until it is, the generated settings still list Bitwarden's
  commercial `sso` service. `start` never downloads images, so it stops with an error instead of fetching that one.
- **The sign-in software must be replaced before going live.** Sign-in still runs on Duende IdentityServer, which needs a
  paid or approved licence for production use. JAM Vault is replacing it instead of licensing it. Until the replacement
  is merged, use this setup for private testing only, with made-up data, and do not open it to customers.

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
   sudo apt install -y docker.io docker-compose-v2 docker-buildx git gnupg
   sudo usermod -aG docker "$USER"
   sudo mkdir -p /opt/jam-vault && sudo chown "$USER" /opt/jam-vault
   ```

4. Type `exit`, then connect again so that the Docker permission takes effect.

Anyone in the `docker` group has full control of the server, so give this user to nobody else.

## Step 3: build JAM Vault

```bash
cd /opt/jam-vault
git clone https://github.com/jamitd/JAM-Vault-Server server
git clone https://github.com/jamitd/JAM-Vault-Clients clients
ln -s server/selfhost/jam-vault.sh jam-vault.sh
./jam-vault.sh build
```

This can take an hour **(guess)**. It ends with `Built server ... and web ...`. The build downloads Microsoft, Node.js,
Alpine and nginx components, and code packages from NuGet and npm. It downloads no Bitwarden server images. Some npm
packages are published by Bitwarden, and they come from npm.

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
5. On the first Admin page, copy the **Installation Id**. You need it in step 8.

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

2. In the web vault, sign in with the test account and select **New organisation**.
3. Under **Licence file**, select **Choose File**, pick `jam-pilot.json`, then select **Submit**.

Each licence works on one installation only and lasts up to 366 days. To renew, sign a new one, then open
**Admin Console**, **Billing**, **Subscription**, and select **Update licence** **(guess: these buttons were read from the
code, not clicked)**. Single sign-on, SCIM, Secrets Manager and Key Connector are off, because that code is not part of
the open-source edition.

## Step 9: close registration and check for outside calls

1. Run `nano /opt/jam-vault/bwdata/env/global.override.env`, change `globalSettings__disableUserRegistration` to `true`,
   and save. Run `./jam-vault.sh start`. People you invite to an organisation can still join.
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

## Looking after it

| Task | How |
|---|---|
| Renew the certificate | Run `./jam-vault.sh start` once a month. Let's Encrypt certificates last 90 days. JAM Vault is offline for a minute or two. |
| Update | `git -C server pull && git -C clients pull && ./jam-vault.sh build && ./jam-vault.sh update ~/backups` |
| See errors | `docker logs jam-vault-identity`, or another name from `./jam-vault.sh status` |
| Stop | `./jam-vault.sh stop` |

An update changes the database, so going back to an older version means restoring the backup made by `update`.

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
- signing licences, and that the server refuses one from another certificate or for another installation

Not tested yet:

- `build`, apart from the database image
- `start` and `update` with every service running, and `install` with Let's Encrypt
- uploading a licence through the web vault, sending email, and the web, phone and desktop apps
