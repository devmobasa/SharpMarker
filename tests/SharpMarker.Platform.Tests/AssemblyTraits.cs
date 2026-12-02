// The Wayland platform layer: its tests load libwayland-client and libxkbcommon and talk to a fake compositor over a Unix socket, so they
// run on the Linux lane only.
[assembly: Trait( "Category", "Linux" )]
