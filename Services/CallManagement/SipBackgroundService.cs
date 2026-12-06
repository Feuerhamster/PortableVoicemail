using System.Net;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;

namespace PortableVoicemail.Services.CallManagement;

public class SipBackgroundService(
    IOptions<SipConfig> config,
    IStatusService statusService,
    ILogger<SipBackgroundService> logger) : BackgroundService
{
    
    private SIPTransport _sipTransport;
    private SIPRegistrationUserAgent? _registration;
    private SIPUserAgent _sipUserAgent;
    
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var transport = CreateSipTransport();
        
        transport.SIPTransportRequestReceived += OnTransportRequestReceived;
        
        var sipUserAgent = new SIPUserAgent(transport, null);

        this._registration = this.RegisterSipUserAgent(transport);
        this._sipTransport = transport;
        this._sipUserAgent = sipUserAgent;
        
        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
            // cancellation fired -> graceful shutdown
        }
    }

    private SIPTransport CreateSipTransport()
    {
        var transport = new SIPTransport();

        if (!string.IsNullOrWhiteSpace(config.Value.PublicIp))
        {
            // overwrite contact host for nat when run in docker container
            transport.ContactHost = config.Value.PublicIp;
        }
        
        transport.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(IPAddress.Any, config.Value.ListenPort)));

        return transport;
    }

    private SIPRegistrationUserAgent RegisterSipUserAgent(SIPTransport transport)
    {
        var registration = new SIPRegistrationUserAgent(
            transport,
            config.Value.Username,
            config.Value.Password,
            config.Value.Registrar,
            config.Value.RegistrationExpirySeconds,
            sendUsernameInContactHeader: true);
        
        registration.RegistrationSuccessful += (uri, _) =>
        {
            logger.LogInformation("SIP registration successful: {Uri}", uri);
            statusService.SetRegistration(true, uri?.ToString(), null);
        };
        registration.RegistrationTemporaryFailure += (uri, _, message) =>
        {
            logger.LogWarning("SIP registration temporary failure: {Uri}: {Message}", uri, message);
            statusService.SetRegistration(false, uri?.ToString(), message);
        };
        registration.RegistrationFailed += (uri, _, message) =>
        {
            logger.LogError("SIP registration failed: {Uri}: {Message}", uri, message);
            statusService.SetRegistration(false, uri?.ToString(), message);
        };
        registration.RegistrationRemoved += (uri, _) =>
        {
            logger.LogWarning("SIP registration removed: {Uri}", uri);
            statusService.SetRegistration(false, uri?.ToString(), "registration removed");
        };
        
        registration.Start();

        return registration;
    }
    
    /// <summary>
    /// Answers stray requests the user agent does not handle
    /// </summary>
    private async Task OnTransportRequestReceived(SIPEndPoint localEndPoint, SIPEndPoint remoteEndPoint, SIPRequest request)
    {
        try
        {
            switch (request.Method)
            {
                case SIPMethodsEnum.OPTIONS or SIPMethodsEnum.REGISTER:
                    await ReplyAsync(request, SIPResponseStatusCodesEnum.Ok);
                    return;
                case SIPMethodsEnum.BYE:
                    // a BYE for a call we never had — the user agent answers BYEs for its own dialogs itself
                    await ReplyAsync(request, SIPResponseStatusCodesEnum.CallLegTransactionDoesNotExist);
                    return;
                case SIPMethodsEnum.INFO:
                {
                    var infoResponse = await callService.HandleInfoAsync(request)
                                       ?? SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.CallLegTransactionDoesNotExist, null);
                    await _sipTransport!.SendResponseAsync(infoResponse);
                    return;
                }
                case SIPMethodsEnum.INVITE when this._sipUserAgent is { IsCallActive: true }:
                    // second caller while a recording is active — the user agent drops these silently
                    await ReplyAsync(request, SIPResponseStatusCodesEnum.BusyHere);
                    logger.LogInformation("Busy: rejected call from {From} while another call is active", request.GetCallerNumber());
                    break;
            }
        }
        catch (Exception e)
        {
            logger.LogWarning("Error handling {Method} request: {Message}", request.Method, e.Message);
        }
    }

    private async Task ReplyAsync(SIPRequest request, SIPResponseStatusCodesEnum status)
    {
        var response = SIPResponse.GetResponse(request, status, null);
        await _sipTransport!.SendResponseAsync(response);
    }

    /// <summary>
    /// REGISTER with expiry 0: clean deregister on all threads
    /// </summary>
    private async Task DeregisterAsync()
    {
        if (_registration is not { } registration)
        {
            return;
        }
        
        var deregistered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Done() => deregistered.TrySetResult();

        registration.RegistrationRemoved += (_, _) => Done();
        registration.RegistrationSuccessful += (_, _) => Done();
        registration.RegistrationFailed += (_, _, _) => Done();
        registration.RegistrationTemporaryFailure += (_, _, _) => Done();

        registration.Stop();
        await Task.WhenAny(deregistered.Task, Task.Delay(TimeSpan.FromSeconds(3)));
    }
    
    private async Task StopSipAsync()
    {
        try
        {
            await this.DeregisterAsync();
        }
        catch (Exception e)
        {
            logger.LogWarning("Error stopping registration: {Message}", e.Message);
        }

        try
        {
            if (this._sipUserAgent.IsCallActive)
            {
                callService.HangupActiveCall();
            }
        }
        catch (Exception e)
        {
            logger.LogWarning("Error hanging up active call: {Message}", e.Message);
        }

        try
        {
            this._sipUserAgent?.Close();
        }
        catch (Exception e)
        {
            logger.LogWarning("Error closing user agent: {Message}", e.Message);
        }

        try
        {
            _sipTransport?.Shutdown();
        }
        catch (Exception e)
        {
            logger.LogWarning("Error shutting down SIP transport: {Message}", e.Message);
        }
    }
}