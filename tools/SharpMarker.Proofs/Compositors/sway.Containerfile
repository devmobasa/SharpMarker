ARG ARCH_BASE=docker.io/library/archlinux:base
FROM ${ARCH_BASE}
# Rolling Arch is intentional: the receipt records the image digest and installed package versions.
RUN pacman -Syu --noconfirm --disable-download-timeout --needed sway grim wtype dbus && setcap -r /usr/bin/sway && pacman -Scc --noconfirm
