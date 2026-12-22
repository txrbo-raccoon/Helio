namespace Helio.Rendering;

/// <param name="task">Receives the window and renderer handles</param>
public struct RenderAction(Action<nint, nint> task, ushort priority = 1, bool executeOnce = false)
{
    public string Id { get; } = Guid.NewGuid().ToString();
    public Action<nint, nint> Task { get; init; } = task;
    public ushort Priority { get; set; } = priority;
    public bool ExecuteOnce { get; init; } = executeOnce;

    public void Invoke(nint windowHandle, nint rendererHandle) => Task.Invoke(windowHandle, rendererHandle);

    public ActionResult TryInvoke(nint windowHandle, nint rendererHandle)
    {
        try
        {
            Invoke(windowHandle, rendererHandle);
            return new ActionResult(true, null);
        }
        catch (Exception ex)
        {
            return new ActionResult(false, ex);
        }
    }
}
