using Microsoft.JSInterop;

namespace NovelReader.Client.Services;

public sealed class NetworkStatusService : IAsyncDisposable
{
    private readonly IJSRuntime _js;
    private DotNetObjectReference<NetworkStatusService>? _self;

    public NetworkStatusService(IJSRuntime js)
    {
        _js = js;
    }

    public bool IsOnline { get; private set; } = true;

    public event Action? Changed;

    public async Task InitializeAsync()
    {
        _self ??= DotNetObjectReference.Create(this);
        IsOnline = await _js.InvokeAsync<bool>("novelReader.network.subscribe", _self);
        Changed?.Invoke();
    }

    [JSInvokable]
    public void OnNetworkChange(bool isOnline)
    {
        IsOnline = isOnline;
        Changed?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("novelReader.network.unsubscribe");
        }
        catch (JSDisconnectedException)
        {
        }

        _self?.Dispose();
        _self = null;
    }
}
