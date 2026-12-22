namespace Helio.Rendering;

public record ActionResult (
    bool Success,
    Exception? Exception
);