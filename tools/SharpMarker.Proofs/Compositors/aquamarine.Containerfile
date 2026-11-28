ARG ARCH_BASE=docker.io/library/archlinux:base
FROM ${ARCH_BASE}
# Same Aquamarine ABI as the installed Hyprland; only nested registry bindings are capped at advertised versions.
RUN pacman -Syu --noconfirm --disable-download-timeout --needed cmake ninja gcc pkgconf hyprwayland-scanner seatd libinput wayland wayland-protocols \
    hyprutils pixman libdrm mesa libglvnd libdisplay-info hwdata && pacman -Scc --noconfirm
WORKDIR /build
RUN curl --fail --location https://github.com/hyprwm/aquamarine/archive/refs/tags/v0.15.1.tar.gz -o source.tar.gz \
    && echo '2f9de98c0bd1b7b1b09c576e390a2fef436449762fb334163c414f0c300296f2  source.tar.gz' | sha256sum --check \
    && tar -xzf source.tar.gz --strip-components=1 \
    && sed -i -E 's/(&[a-z0-9_]+_interface), ([0-9]+)\)/\1, std::min(version, \2u))/' src/backend/Wayland.cpp \
    && cmake -S . -B out -G Ninja -DCMAKE_BUILD_TYPE=Release \
    && cmake --build out --target aquamarine --parallel 2 \
    && mkdir /library && cp -a out/libaquamarine.so* /library/ \
    && pacman -Q > /library/packages.txt
