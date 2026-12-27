# Try JAM Vault on a Windows laptop

This runs the server and web vault on your own laptop, in Docker Desktop. Nobody else can reach it, and it needs no
domain, email account or bought certificate.

> [!CAUTION]
> For testing only. Use made-up names and passwords.

## What the laptop needs

- Windows 10 or 11 with an Intel or AMD processor. Snapdragon (ARM) laptops will not work.
- Docker Desktop.
- 8 GB of memory, or better 16 GB, and 10 GB of free disk space (estimates).
- An internet connection. The first start downloads about 1.5 GB (an estimate), including Microsoft SQL Server.

## Start it

1. Open **Docker Desktop** from the **Start** menu. Wait until the bottom left corner says **Engine running**.
2. Find `JAM-Vault-Test.zip` in your **Downloads** folder. Right-click it, select **Extract All**, then **Extract**.
3. Open the new `JAM-Vault-Test` folder, and the folder inside it, until you see `1-Start`.
4. Double-click **1-Start**. If Windows shows "Windows protected your PC", select **More info**, then **Run anyway**.
5. Leave the black window open. The first start takes several minutes. When it is ready, your browser opens
   JAM Vault. The address is <https://localhost:8787>, or has another number if Windows has set that one aside.
6. The browser warns that the connection is not private. That is expected, because the certificate was made on your
   laptop. In Edge or Chrome select **Advanced**, then **Continue to localhost (unsafe)** or **Proceed to localhost
   (unsafe)**. Do this for this address only.

## Make a test account

1. Select **Create account**.
2. Type a made-up address such as `test@example.com` and a name, then select **Continue**. No email is sent.
3. Type a made-up master password of at least 12 characters in both boxes. Clear **Check known data breaches for this
   password** if you want nothing to leave the laptop. Select **Create account**.
4. On the browser extension page, select **Add it later**, then **Skip to web app**.
5. If a welcome message appears, select **Skip**.
6. Select **Add**, then **Login**. Fill in a made-up item and select **Save**.

## Open the Admin page

The Admin page has no password. It emails a sign-in link, and in this test every email goes to an inbox on the laptop.
The black window from **1-Start** shows both addresses. They are the JAM Vault address with `/admin` or `/inbox` added,
such as <https://localhost:8787/admin> and <https://localhost:8787/inbox>.

1. Open the `/admin` address. Type `admin@example.com` and select **Continue**.
2. Open the `/inbox` address in a new tab. Select the email called **[Admin] Continue Logging In**.
3. Select **Log In Now** in the email. A new tab opens.
4. The first time, it shows a QR code. Scan it with an authenticator app on your phone, such as Microsoft Authenticator,
   and type the 6-digit code. Save the recovery code it shows, in case you lose the phone.
5. After that, it asks for a code from the app each time.

Emails about new devices and password hints also arrive in the test inbox. Nothing is sent to real addresses.

## Updates

It updates itself at 3 am with whatever was merged into the server and web vault that day. If the laptop is off or asleep,
it updates soon after Docker Desktop is next running, and JAM Vault is away for a few minutes while it does.

- **Let it start with Windows**: open **Docker Desktop**, select the **gear** at the top right, then **General**, tick
  **Start Docker Desktop when you sign in to your computer**, and select **Apply**.
- **Update now**: open the Admin page, select **Server updates**, then **Check for updates**, then **Install version ...**.

The test accounts are saved before each update. If a new version does not work, the old version and the saved accounts are
put back.

## Stop it, start it again, or remove it

| To do this | Double-click |
|---|---|
| Stop it and keep the test accounts | **2-Stop** |
| Start it again | **1-Start** |
| Delete it with all its test data | **3-Delete-everything**, then press **Y** |

Coming from a download made before automatic updates: double-click **1-Start** in the new folder, without stopping or
deleting anything first. The test accounts and the address are kept. Then delete the old folder, because its **1-Start**
would put the old version back.

## What does not work here

- Real email. Everything goes to the test inbox, and new accounts are not asked to confirm their address.
- Organisations and premium features, because they need a licence signed for this installation.
- Phones and other computers, because the address only works on the laptop itself.

The full installation for a real server is in [`../README.md`](../README.md).

## If it does not start

- **"Docker Desktop is not running"**: do step 1 and try again.
- **"ports are not available"**: restart the laptop and try again.
- **"denied" or "unauthorized" while downloading**: the package on GitHub is still private. See below.
- **Anything else**: take a screenshot of the black window. The last lines say what went wrong.

## For developers

GitHub Actions builds and tests the image (`build.sh`), and `../updater` runs it. `pack.sh` makes the download for Windows.
It only changes when the Windows files do, because everything else updates itself.

The package <https://github.com/users/jamitd/packages/container/jam-vault/settings> must be public.
