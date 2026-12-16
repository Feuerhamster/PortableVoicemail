# PortableVoicemail

> Phone answering machine as a SIP client in one convenient Docker container

Built mainly for chaos computer club events and the phone systems there but it is just a sip client, it should probably work with most voip servers. 

![webinterface screenshot](screenshot.png)

## Features
- **Works with:** Eventphone/EPVPN & FritzBox
- **Highly configurable:** Custom greeting-announcement, save missed calls, answering timeout, recording limits and more
- **Nice Webinterface:** A user-friendly and simple webinterface with a design inspired by 40C3
- **No Database required:** Everything is stored on disk with a configurable directory
- **Privacy-Abort:** Callers can press 0 on their phone during a recording to cancel and delete the voicemail
- **Push-Notifications:** Use [ntfy.sh](https://ntfy.sh/) to get push notifications
- **Spam protection:** Integrated rate limiter for calls with sensible defaults
- **Open-Source:** Do what you want with it, and feel free to contribute
- Already prepared with generic but high quality greeting-announcements in 3 voices (androgynous, feminine, masculine)

## Installation & Usage

### docker compose

### 

## Configuration

The app can be configured in two ways both can be combined, environment variables overwrite values in the config file:

1. **appsettings.json** mount your own file into the container (`-v ./appsettings.json:/app/appsettings.json`). You can copy the file from this repo to use as a base.
2. **Environment variables:** use the pattern `Section__Property` (double underscore) to set values.

For most stuff there are already reasonable defaults, for a basic setup, only minimal configuration is required.

For more details, see: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/?view=aspnetcore-10.0#configuration-keys-and-values

### Verify configuration

In the webinterface, click the "Status" in the titlebar or go to `/status` in the browser.
There you find a debug page with all relevant options.

> **Tip:** There is also a convenient QR Code to scan with your phone for the ntfy notifications.


### Integrated Greeting announcements
PortableVoicemail ships with three text to speech audio greetings.
You can choose a voice by changing the `Voicemail__DefaultGreetingVoiceType` option.

- `0` - Androgynous voice
- `1` - Feminine voice
- `2` - Masculine voice

### Custom greeting announcement
The greeting announcement is the audio that plays when the voicemail picks up and before the recording "beep" starts.
You can record your own audio and use it:

1. Format a file as a **.wav with 8khz, 16 bit and mono audio**
2. Mount it into the docker container (in `/app/` which is the path in the container where the asp.net core app runs)
3. Change the `Voicemail__GreetingPath` config to your audio file (you dont need the `/app/` here i think)
4. You can verify the correct file by opening the web interface and clicking on the "status" in the titlebar.

> **Tip:** Since PortableVoicemail has an integrated privacy abort feature, you should mention that in your recording


### `Sip` SIP client configuration and transport options

| Option | Default | Description |
| --- | --- | --- |
| `Registrar` | *(required)* | SIP server to register with|
| `Username` | *(required)* | SIP account username|
| `Password` | *(required)* | SIP account password|
| `RegistrationExpirySeconds` | `300` | How often the registration is refreshed (60–3600)|
| `ListenPort` | `5060` | Local SIP listening port (1–65535)|
| `RtpPort` | `40000` | RTP port for audio; RTCP uses the next port (1024–65534) |
| `PublicIp` | *(auto-detect)* | Public IPv4 for NAT deployments; empty = auto-detect |

### `Voicemail` recording & storage

| Option | Default | Description |
| --- | --- | --- |
| `DataDir` | `./data` | Directory where voicemails are stored|
| `GreetingPath` | `./data/greeting.wav` | Custom greeting audio. If the file is missing, the built-in greeting selected via `DefaultGreetingVoiceType`|
| `DefaultGreetingVoiceType` | `0` | Itegrated greetings (generic text to speech audio)|
| `AnswerAfterSeconds` | `0` | Seconds the call rings before voicemail answers|
| `MaxRecordingSeconds` | `120` | Maximum message length (1–3600)|
| `MinRecordingSeconds` | `2` | Recordings shorter than this are discarded (0–60)|
| `SaveVoicemailsWithoutRecording` | `true` | Also save calls that left no audio (e.g. caller hung up immediately) as "missed call"|


### `Ntfy` push notifications

| Option | Default | Description |
| --- | --- | --- |
| `Enabled` | `false` | Send a push notification for new voicemails|
| `Url` | `https://ntfy.sh` | ntfy server, point this to a self-hosted instance if you have one|
| `TopicName` | `portable_voicemail` | Topic to publish to (1–31 chars, only camel case or kebab case, numbers and letters only) |
| `Token` | *(none)* | Optional token if the topic requires authentication|

### `VoicemailRateLimiter` call rate limiting for spam protection

It's a sliding window rate limiter (the default one from asp.net core), the segments are calculated automatically.

| Option | Default | Description |
| --- | --- | --- |
| `Enabled` | `true` | When enabled, limit how often the voicemail can be called within a time window. Callers will get a "busy" response if they exceed the limits. |
| `TimeframeMinutes` | `3` | Window size in minutes (2–10). |
| `CallsPerTimeframe` | `3` | Accepted calls per window; further calls are rejected (2–20). |

## Contribution

Feel free to open issues, fork it and submit pull requests.
I don't have much rules for that, just try to be reasonable please.

---
  
*AI content notice: There initially was a shitty proof of concept assisted by an LLM, but this thing here is a fresh and clean codebase, entirely made by hand because fuck vibecoding. I had fun writing this little project myself during this dystopian timeline, and my code is much better anyway.*