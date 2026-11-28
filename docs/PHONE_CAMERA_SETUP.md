# Phone Camera Setup & Troubleshooting (SmartAttendance)

Mobile browsers (Chrome on Android, Safari on iPhone) require a **secure context (HTTPS or `localhost`)** before allowing live camera access via `navigator.mediaDevices.getUserMedia`.

When accessing SmartAttendance from a phone over your local Wi-Fi, use the `lan-https` launch profile.

---

## 1. If Your PC's LAN IP Changes (DHCP)

Your router may assign a new local IPv4 address (for example `192.168.1.5` instead of `192.168.1.2`).
If that happens, regenerate the development certificate so its Subject Alternative Name (SAN) matches the new IP:

```powershell
.\scripts\setup-lan-https.ps1
```

Or specify the IP explicitly:

```powershell
.\scripts\setup-lan-https.ps1 -Ip 192.168.1.5
```

Then restart the app:

```powershell
dotnet run --launch-profile lan-https
```

---

## 2. Plan B (Testing Only): Chrome Insecure-Origin Flag

If the camera still does not start after accepting the self-signed certificate warning on `https://<LAN-IP>:7254`, you can temporarily treat your HTTP LAN URL as secure in Android Chrome (for local testing only):

1. Open Chrome on your Android phone and go to:
   `chrome://flags/#unsafely-treat-insecure-origin-as-secure`
2. Set the flag to **Enabled**.
3. In the text box below it, enter your exact HTTP origin (for example `http://192.168.1.2:5254`).
4. Tap **Relaunch** at the bottom of Chrome.
5. Open `http://192.168.1.2:5254` and test **Start Camera**.

> **Note:** This only works in Chrome and should be disabled again after testing.

---

## 3. Plan C: Cloudflare Quick Tunnel (Trusted HTTPS)

If you want a real, browser-trusted HTTPS link without certificate warnings on phones, you can use a temporary Cloudflare Quick Tunnel:

```powershell
cloudflared tunnel --url http://localhost:5254
```

### Security Warning
- A Cloudflare Quick Tunnel makes your local SmartAttendance server **publicly reachable on the internet** while the command is running.
- Use it **only temporarily** for testing, make sure your **Admin password is strong**, and press `Ctrl + C` to stop the tunnel immediately after testing.
- If you decide to use a reverse proxy / tunnel like `cloudflared`, ASP.NET Core should also have `ForwardedHeaders` middleware (`X-Forwarded-Proto` and `X-Forwarded-For`) configured in `Program.cs` so HTTPS scheme detection and redirects work properly behind the tunnel.

---

## 4. Fallback Without Live Video

On the Student Scan page, **Scan from photo** (uses the phone's native camera app to take a picture of the QR) and **manual token entry** both work even on plain HTTP.
