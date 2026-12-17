# PortableVoicemail advanced configuration

The app can be configured in two ways, both can be combined, environment variables overwrite values in the config file:

1. **appsettings.json** mount your own file into the container (`-v ./appsettings.json:/app/appsettings.json`). You can copy the file from this repo to use as a base.
2. **Environment variables:** use the pattern `Section__Property` (double underscore) to set values.

For most stuff there are already reasonable defaults, for a basic setup, only minimal configuration is required.

For more details, see: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/?view=aspnetcore-10.0#configuration-keys-and-values

### Verify configuration

In the webinterface, click the "Status" in the titlebar or go to `/status` in the browser.
There you find a debug page with all relevant options.

### `Sip` SIP client configuration and transport options

| Option | Default | Description |
| --- | --- | --- |
| `Registrar` | *(required)* | SIP server to register with|
| `Username` | *(required)* | SIP account username|
| `Password` | *(required)* | SIP account password|
| `RegistrationExpirySeconds` | `600` | How often the registration is refreshed (60–3600)|
| `ListenPort` | `5060` | Local SIP listening port (1–65535)|
| `RtpPort` | `40000` | RTP port for audio; RTCP uses the next port (1024–65534) |
| `PublicIp` | *(auto-detect)* | Public IPv4 for NAT deployments; empty = auto-detect |

### `Voicemail` recording & storage

| Option | Default | Description |
| --- | --- | --- |
| `DataDir` | `./data` | Directory where voicemails are stored|
| `GreetingPath` | `./data/greeting.wav` | Custom greeting audio. If the file is missing, the built-in greeting selected via `DefaultGreetingVoiceType`|
| `DefaultGreetingVoiceType` | `0` | Integrated greetings (generic text to speech audio)|
| `AnswerAfterSeconds` | `0` | Seconds the call rings before voicemail answers|
| `MaxRecordingSeconds` | `120` | Maximum message length (1–3600)|
| `MinRecordingSeconds` | `2` | Recordings shorter than this are discarded (0–60)|
| `SaveVoicemailsWithoutRecording` | `true` | Also save calls that left no audio (e.g. caller hung up immediately) as "missed call"|


### `Ntfy` push notifications

| Option | Default | Description |
| --- | --- | --- |
| `Enabled` | `false` | Send a push notification for new voicemails|
| `Url` | `https://ntfy.sh` | ntfy server, point this to a self-hosted instance if you have one|
| `TopicName` | `portable_voicemail` | Topic to publish to (1–31 chars, only camel/snake/kebab case, numbers and letters only) |
| `Token` | *(none)* | Optional token if the topic requires authentication|


### `Auth` Authentication options

Password auth for the webinterface. The authentication can be disabled so you can use your own webserver or an oauth proxy.

| Option | Default | Description |
| --- | --- | --- |
| `Enabled` | `false` | Activate authentication in the app |
| `Password` | (required if enabled) | The password you wanna use|


### `VoicemailRateLimiter` call rate limiting for spam protection

It's a sliding window rate limiter (the default one from asp.net core), the segments are calculated automatically.

| Option | Default | Description |
| --- | --- | --- |
| `Enabled` | `true` | When enabled, limit how often the voicemail can be called within a time window. Callers will get a "busy" response if they exceed the limits. |
| `TimeframeMinutes` | `3` | Window size in minutes (2–10). |
| `CallsPerTimeframe` | `3` | Accepted calls per window; further calls are rejected (2–20). |

