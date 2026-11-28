#define _GNU_SOURCE
#include <wayland-client.h>
#include "layer.h"
#include "fractional.h"
#include "viewport.h"
#include <sys/mman.h>
#include <unistd.h>
#include <fcntl.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
#include <time.h>
#include "scale.h"

static struct wl_display *display;
static struct wl_compositor *compositor;
static struct wl_shm *shm;
static struct zwlr_layer_shell_v1 *shell;
static struct wp_fractional_scale_manager_v1 *fractional;
static struct wp_viewporter *viewporter;
static int logical_w,logical_h,ready,released=1,frame_done;
static uint32_t preferred;
static double now(void){struct timespec t;clock_gettime(CLOCK_MONOTONIC,&t);return t.tv_sec+t.tv_nsec/1e9;}
static void global(void*d,struct wl_registry*r,uint32_t name,const char*interface,uint32_t version){
    (void)d;
    if(!strcmp(interface,"wl_compositor"))compositor=wl_registry_bind(r,name,&wl_compositor_interface,version<4?version:4);
    else if(!strcmp(interface,"wl_shm"))shm=wl_registry_bind(r,name,&wl_shm_interface,1);
    else if(!strcmp(interface,"zwlr_layer_shell_v1"))shell=wl_registry_bind(r,name,&zwlr_layer_shell_v1_interface,1);
    else if(!strcmp(interface,"wp_fractional_scale_manager_v1"))fractional=wl_registry_bind(r,name,&wp_fractional_scale_manager_v1_interface,1);
    else if(!strcmp(interface,"wp_viewporter"))viewporter=wl_registry_bind(r,name,&wp_viewporter_interface,1);
}
static void removed(void*d,struct wl_registry*r,uint32_t name){(void)d;(void)r;(void)name;}
static const struct wl_registry_listener registry_listener={global,removed};
static void scale(void*d,struct wp_fractional_scale_v1*s,uint32_t units){(void)d;(void)s;preferred=units;}
static const struct wp_fractional_scale_v1_listener scale_listener={scale};
static void configure(void*d,struct zwlr_layer_surface_v1*l,uint32_t serial,uint32_t w,uint32_t h){(void)d;logical_w=w;logical_h=h;ready=1;zwlr_layer_surface_v1_ack_configure(l,serial);}
static void closed(void*d,struct zwlr_layer_surface_v1*l){(void)d;(void)l;fprintf(stderr,"layer closed\n");exit(2);}
static const struct zwlr_layer_surface_v1_listener layer_listener={configure,closed};
static void release(void*d,struct wl_buffer*b){(void)d;(void)b;released=1;}
static const struct wl_buffer_listener buffer_listener={release};
static void done(void*d,struct wl_callback*c,uint32_t time){(void)d;(void)time;frame_done=1;wl_callback_destroy(c);}
static const struct wl_callback_listener callback_listener={done};
static int compare(const void*a,const void*b){double x=*(const double*)a,y=*(const double*)b;return(x>y)-(x<y);}
int main(int argc,char**argv){
    setbuf(stdout,NULL); if(argc!=2 && argc!=5){fprintf(stderr,"usage: client probe | integer/fractional/display raw W H\n");return 2;}
    display=wl_display_connect(NULL);if(!display)return 2;
    struct wl_registry*r=wl_display_get_registry(display);wl_registry_add_listener(r,&registry_listener,NULL);wl_display_roundtrip(display);
    if(!compositor||!shm||!shell||!fractional||!viewporter){fprintf(stderr,"missing protocol\n");return 2;}
    struct wl_surface*s=wl_compositor_create_surface(compositor);
    struct wp_fractional_scale_v1*f=wp_fractional_scale_manager_v1_get_fractional_scale(fractional,s);wp_fractional_scale_v1_add_listener(f,&scale_listener,NULL);
    struct zwlr_layer_surface_v1*l=zwlr_layer_shell_v1_get_layer_surface(shell,s,NULL,ZWLR_LAYER_SHELL_V1_LAYER_OVERLAY,"sharpmarker-next-spike");
    zwlr_layer_surface_v1_add_listener(l,&layer_listener,NULL);zwlr_layer_surface_v1_set_anchor(l,15);zwlr_layer_surface_v1_set_exclusive_zone(l,-1);
    wl_surface_commit(s);while(!ready)if(wl_display_dispatch(display)<0)return 2;
    // Hyprland sends preferred_scale when the surface enters its output, after mapping.
    // Map a transparent seed pixel through a viewport; it is excluded from measurements.
    int seed_fd=memfd_create("scale-seed",MFD_CLOEXEC);if(seed_fd<0||ftruncate(seed_fd,4)<0)return 2;
    struct wl_shm_pool*seed_pool=wl_shm_create_pool(shm,seed_fd,4);
    struct wl_buffer*seed=wl_shm_pool_create_buffer(seed_pool,0,1,1,4,WL_SHM_FORMAT_ARGB8888);close(seed_fd);
    struct wp_viewport*seed_viewport=wp_viewporter_get_viewport(viewporter,s);wp_viewport_set_destination(seed_viewport,logical_w,logical_h);
    wl_surface_attach(s,seed,0,0);wl_surface_damage_buffer(s,0,0,1,1);wl_surface_commit(s);
    while(!preferred)if(wl_display_dispatch(display)<0)return 2;
    wp_viewport_destroy(seed_viewport);
    printf("INFO %d %d %u\n",logical_w,logical_h,preferred);
    if(!strcmp(argv[1],"probe")){wl_display_disconnect(display);return 0;}
    double factor=!strcmp(argv[1],"integer")?2.0:preferred/120.0;
    int w=atoi(argv[3]),h=atoi(argv[4]);size_t size=(size_t)w*h*4;
    if(w!=buffer_dimension(logical_w,!strcmp(argv[1],"integer")?240:preferred)||h!=buffer_dimension(logical_h,!strcmp(argv[1],"integer")?240:preferred)){fprintf(stderr,"raw dimensions mismatch\n");return 2;}
    uint32_t*base=malloc(size);FILE*in=fopen(argv[2],"rb");if(!in||!base||fread(base,1,size,in)!=size)return 2;fclose(in);
    int fd=memfd_create("scale-spike",MFD_CLOEXEC);if(fd<0||ftruncate(fd,size)<0)return 2;
    uint32_t*pixels=mmap(NULL,size,PROT_READ|PROT_WRITE,MAP_SHARED,fd,0);if(pixels==MAP_FAILED)return 2;memcpy(pixels,base,size);
    struct wl_shm_pool*pool=wl_shm_create_pool(shm,fd,size);struct wl_buffer*buffer=wl_shm_pool_create_buffer(pool,0,w,h,w*4,WL_SHM_FORMAT_ARGB8888);wl_buffer_add_listener(buffer,&buffer_listener,NULL);close(fd);
    if(factor==2)wl_surface_set_buffer_scale(s,2);
    else{struct wp_viewport*v=wp_viewporter_get_viewport(viewporter,s);wp_viewport_set_destination(v,logical_w,logical_h);wl_surface_set_buffer_scale(s,1);}
    if(!strcmp(argv[1],"display")){
        struct wl_callback*c=wl_surface_frame(s);wl_callback_add_listener(c,&callback_listener,NULL);
        wl_surface_attach(s,buffer,0,0);wl_surface_damage_buffer(s,0,0,w,h);wl_surface_commit(s);
        while(!frame_done)if(wl_display_dispatch(display)<0)return 2;
        printf("DISPLAYED %d %d\n",w,h);getchar();wl_display_disconnect(display);munmap(pixels,size);free(base);return 0;
    }
    double times[120],cpu[120];int old_x=100,left=0,right=0,top=(int)floor(200*factor),bottom=(int)ceil(230*factor);
    for(int i=-30;i<120;i++){
        while(!released)if(wl_display_dispatch(display)<0)return 2;
        int x=100+((i+40)%20)*10;double began=now();
        left=(int)floor(fmin(old_x,x)*factor);right=(int)ceil((fmax(old_x,x)+50)*factor);
        int nl=(int)floor(x*factor),nr=(int)ceil((x+50)*factor);
        for(int y=top;y<bottom;y++){memcpy(pixels+(size_t)y*w+left,base+(size_t)y*w+left,(right-left)*4);for(int px=nl;px<nr;px++)pixels[(size_t)y*w+px]=0xffdc3c28;}
        if(i>=0){cpu[i]=(now()-began)*1000;}
        frame_done=0;released=0;
        struct wl_callback*c=wl_surface_frame(s);wl_callback_add_listener(c,&callback_listener,NULL);wl_surface_attach(s,buffer,0,0);
        if(i==-30)wl_surface_damage_buffer(s,0,0,w,h);else wl_surface_damage_buffer(s,left,top,right-left,bottom-top);
        began=now();wl_surface_commit(s);while(!frame_done)if(wl_display_dispatch(display)<0)return 2;
        if(i>=0){times[i]=(now()-began)*1000;}
        old_x=x;
    }
    qsort(times,120,sizeof(double),compare);qsort(cpu,120,sizeof(double),compare);
    printf("DONE %.6f %.6f %d %d %d %d\n",times[113],cpu[113],left,top,right-left,bottom-top);
    getchar();wl_display_disconnect(display);munmap(pixels,size);free(base);return 0;
}
