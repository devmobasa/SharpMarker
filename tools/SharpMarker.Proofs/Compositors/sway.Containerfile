# archlinux:base of 2026-11-08, by digest, with the packages of a fixed Arch archive day, so a proof that starts failing did not change its
# compositor. Move both together. The receipt still records the image digest and installed package versions.
ARG ARCH_BASE=docker.io/library/archlinux@sha256:d4594bb2300cba11f41c2f27923eb56f63d9988909c402f9c95517d1e362c899
FROM ${ARCH_BASE}
RUN printf 'Server = https://archive.archlinux.org/repos/2026/11/07/$repo/os/$arch\n' > /etc/pacman.d/mirrorlist \
    && pacman -Syuu --noconfirm --disable-download-timeout --needed sway grim wtype dbus \
    && setcap -r /usr/bin/sway && pacman -Scc --noconfirm
