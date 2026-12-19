// Linux emulator test fixture. No hardware devices or hotplug events exist
// in this profile. Never link this library into the desktop or Vita game.
#include <stddef.h>
#include <stdlib.h>
#include <sys/eventfd.h>
#include <unistd.h>
#include <stdio.h>
#include <sys/types.h>

static int empty;
void *udev_new(void){return &empty;}
void *udev_unref(void *u){return NULL;}
void *udev_enumerate_new(void *u){return &empty;}
void *udev_enumerate_unref(void *u){return NULL;}
int udev_enumerate_scan_devices(void *u){return 0;}
int udev_enumerate_add_match_subsystem(void *u,const char *s){return 0;}
int udev_enumerate_add_match_property(void *u,const char *s,const char *v){return 0;}
void *udev_enumerate_get_list_entry(void *u){return NULL;}
void *udev_list_entry_get_next(void *u){return NULL;}
const char *udev_list_entry_get_name(void *u){return NULL;}
const char *udev_list_entry_get_value(void *u){return NULL;}
void *udev_device_unref(void *u){return NULL;}
void *udev_device_new_from_syspath(void *u,const char *s){return NULL;}
void *udev_device_new_from_devnum(void *u,char type,dev_t n){return NULL;}
void *udev_device_get_parent_with_subsystem_devtype(void *u,const char *s,const char *t){return NULL;}
const char *udev_device_get_action(void *u){return NULL;}
const char *udev_device_get_devnode(void *u){return NULL;}
const char *udev_device_get_subsystem(void *u){return NULL;}
const char *udev_device_get_driver(void *u){return NULL;}
const char *udev_device_get_syspath(void *u){return NULL;}
const char *udev_device_get_property_value(void *u,const char *s){return NULL;}
const char *udev_device_get_sysattr_value(void *u,const char *s){return NULL;}
dev_t udev_device_get_devnum(void *u){return 0;}
void *udev_monitor_new_from_netlink(void *u,const char *s){
    int *fd=malloc(sizeof(*fd));if(!fd)return NULL;
    *fd=eventfd(0,EFD_NONBLOCK|EFD_CLOEXEC);
    if(*fd<0){free(fd);return NULL;}
    fputs("Headless test monitor ready\n",stderr);
    return fd;
}
int udev_monitor_get_fd(void *m){return m?*(int *)m:-1;}
int udev_monitor_enable_receiving(void *m){return 0;}
int udev_monitor_filter_add_match_subsystem_devtype(void *m,const char *s,const char *t){return 0;}
void *udev_monitor_receive_device(void *m){return NULL;}
void *udev_monitor_unref(void *m){if(m){close(*(int *)m);free(m);}return NULL;}
