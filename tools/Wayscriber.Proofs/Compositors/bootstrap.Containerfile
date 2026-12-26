FROM scratch
# Build context: the checksum-verified official 2026-11-01 bootstrap, repacked into rootfs.tar in ignored output.
ADD rootfs.tar /
# Freeze the archive to the last complete day before acceptance; KWin selects its earlier coherent archive itself.
RUN pacman-key --init && pacman-key --populate archlinux \
    && sed -i 's/^#DisableSandboxFilesystem/DisableSandboxFilesystem/' /etc/pacman.conf \
    && printf 'Server = https://archive.archlinux.org/repos/2026/11/07/$repo/os/$arch\n' > /etc/pacman.d/mirrorlist
