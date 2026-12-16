namespace MouseMasterStudio.Models;

public sealed class StudioConfig
{
    public string MovePreset { get; set; } = "WASD";          // WASD | IJKL | ArrowsOnly
    public string ScrollPreset { get; set; } = "ToggleMode";  // ToggleMode | KJHL
    public string ScrollToggleKey { get; set; } = "space";    // Key in active mode to enter wheel-mode

    public string LeftClickKey { get; set; } = "q";
    public string RightClickKey { get; set; } = "e";
    public string MiddleClickKey { get; set; } = "z";
    public string DragToggleKey { get; set; } = "v";
    public bool AutoExitOnLeftClick { get; set; } = false;

    public string ScrollModeKey { get; set; } = "s";
    public string UiHintModeKey { get; set; } = "space";
    public string GridModeKey { get; set; } = "g";
    public string RecursiveModeKey { get; set; } = "c";
    public string MonitorModeKey { get; set; } = "m";

    public int MouseInitialVelocity { get; set; } = 180;
    public int MouseMaxVelocity { get; set; } = 650;
    public int MouseAcceleration { get; set; } = 900;

    public int WheelInitialVelocity { get; set; } = 1000;
    public int WheelMaxVelocity { get; set; } = 2500;
    public int WheelAcceleration { get; set; } = 800;
}
