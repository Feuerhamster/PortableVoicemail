# PortableVoicemail

> Phone answering machine as a SIP client in one convenient Docker container

Built mainly for chaos computer club events and the phone systems there but it is just a sip client, it should probably work with most voip servers.  
It is built with ASP.NET Core (.NET 10) MVC + SipSorcery.

![webinterface screenshot](screenshot.png)

## Features
- **Works with:** Eventphone/EPVPN & FritzBox (I tested with those, should probably work with any standard sip server)
- **Highly configurable:** Custom greeting-announcement, save missed calls, answering timeout, recording limits and more
- **Integrated greetings:** Ships with three generic but high quality integrated audio greetings for your voicemail in 3 voices (androgynous, feminine, masculine)
- **Nice Webinterface:** A user-friendly and simple webinterface with a design inspired by 40C3
- **No Database required:** Everything is stored on disk with a configurable directory
- **Privacy-Abort:** Callers can press 0 on their phone during a recording to cancel and delete the voicemail
- **Push-Notifications:** Use [ntfy.sh](https://ntfy.sh/) to get push notifications
- **Spam protection:** Integrated rate limiter for calls with sensible defaults
- **Optional authentication:** Enable or disable password auth or use your own webserver/oauth-proxy for the webinterface.
- **Open-Source:** Do what you want with it, and feel free to contribute

## Installation & Usage

### Docker Compose quickstart

Easiest way to use PortableVoicemail is with docker compose, just copy the section down below, replace the values and start up.  
The app will start on `http://<server-ip>:8080`.

```yaml
services:
  portable_voicemail:
    image: ghcr.io/feuerhamster/portable-voicemail:latest
    environment:
      Sip__Registrar: Hostname
      Sip__Username: XXXX
      Sip__Password: XXXX
      Auth__Enabled: true # disable if you use an oauth proxy
      Auth__Password: XXX # set your password for the webinterface here
    ports:
      - 8080:8080/tcp
    volumes:
      - "./data/:/app/data/"
```

You can overwrite the default port with the `ASPNETCORE_HTTP_PORTS` env variable.

It is reccommended to run the mailbox UI behind a reverse proxy for TLS, when you do this you should make sure the 8080 port is not exposed publically. Either use the firewall of your VPS host (docker bypasses ufw) or bind the webinterface port local only by changing the `ports` bind to `127.0.0.1:8080:8080/tcp`.

### Usage with Eventphone

There are two ways to use the voicemail with Eventphone.

#### As forward (usually the most reasonable variant)
PortableVoicemail needs its own SIP account, you redirect your calls from your other extension to this one after a timeout.

1. Create a new SIP Extension in Guru3 specifically for your voicemail
2. Start the container with the sip credentials
3. Go into your main extensions settings
4. Under **Call forwarding** set *Forward mode* to *Active*
5. Put your voicemail's extension in *To extension*
6. Set *Activate forward after* to the timeout you want for the voicemail to pick up
7. You can leave the forward active all the time, it will only kick in after the timeout

<details>
    <summary>Callgroups</summary>

#### In a callgroup

1. Create a new SIP Extension in Guru3 specifically for your voicemail
2. Set the env variable `Voicemail__AnswerAfterSeconds` to the number of seconds you want the voicemail to pick up. This is basically the timeout from the forward. You have to configure it here separately because PortableVoicemail picks up instantly by default, which is correct if it works with a forward, but in a callgroup it gets the call directly, so you need this.
3. Start the container with the sip credentials
4. Add the voicemail's extension to your callgroup

</details>

### Usage with FritzBox

You can use it with a FitzBox, or any other standard sip server too!
Please set the `Voicemail__AnswerAfterSeconds` option, because by default PortableVoicemail picks up calls instantly.

## Configuration

### Enable push notifications

1. Set `Ntfy__Enabled` set to `true`
2. Set `Ntfy__PublicWebinterfaceUrl` to the url your PortableVoicemail webinterface is reachable for you in the network. This is used so you can be redirected to the voicemails when clicking the push notifications. If you don't set it, it will default to null and your push notifications don't redirect on click.
3. Restart the container
4. Go into the webinterface and click on the status in the titlebar
5. You will see a convenient qr code to scan with your phone

### Integrated Greeting announcements
PortableVoicemail ships with three text to speech audio greetings.
You can choose a voice by setting the `Voicemail__DefaultGreetingVoiceType` option.

- `0` - Androgynous voice (default one)
- `1` - Feminine voice
- `2` - Masculine voice

### Custom greeting announcement
The greeting announcement is the audio that plays when the voicemail picks up and before the recording "beep" starts.
You can record your own audio and use it:

1. Format a file as a **.wav with 8khz, 16 bit and mono audio** and name it `greeting.wav`
2. Put it into the mounted data directory (`/app/data/` mount of the container)
3. You can verify the correct file by opening the web interface and clicking on the "status" in the titlebar.

> **Tip:** Since PortableVoicemail has an integrated privacy abort feature (press 0 to delete recording), you should mention that in your greeting.
> Also the default greeting has a short intro sound so caller's don't get confused that this isn't a human picking up.
> I recommend you doing the same and inserting something with an audio editor. Also make sure to normalize the volume level of your recording.

## Advanced configuration
For more options and detailed instructions, please see [CONFIGURATION.md](CONFIGURATION.md)

## Contribution

Feel free to open issues, fork it and submit pull requests.
I don't have much rules for that, just try to be reasonable please.

---
  
*AI content notice: There initially was a shitty proof of concept assisted by an LLM, but this thing here is a fresh and clean codebase, entirely made by hand because fuck vibecoding. I had fun writing this little project myself during this dystopian timeline, and my code is much better anyway.*
