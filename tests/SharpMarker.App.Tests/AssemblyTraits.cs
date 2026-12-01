// The Linux app's composition root: its tests start the Wayland overlay, the daemon and Linux helpers, so they run on the Linux lane only.
[assembly: Trait( "Category", "Linux" )]
