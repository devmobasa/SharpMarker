ARG ARCH_BASE=docker.io/library/archlinux:base
FROM ${ARCH_BASE}
# KWin 6.8 removed virtual QPainter and requires a render device. This coherent Arch snapshot has 6.7.5 with QPainter.
# libkscreen supplies kscreen-doctor; qt6-tools supplies qdbus for the private scripting API.
RUN printf 'Server = https://archive.archlinux.org/repos/2026/10/01/$repo/os/$arch\n' > /etc/pacman.d/mirrorlist \
    && pacman -Syuu --noconfirm --disable-download-timeout --needed kwin libkscreen dbus qt6-tools \
    && setcap -r /usr/bin/kwin_wayland && pacman -Scc --noconfirm
