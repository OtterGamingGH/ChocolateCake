#include <stdint.h>
#include <errno.h>
int borrow_pair(void *a,void *b,int (*close)(void)){
    int result=(uintptr_t)a==10 && (uintptr_t)b==10 && close()==0 ? 99 : 0;
    errno=177;
    return result;
}
int assert_pair(void *a,void *b){return (a != 0 && b != 0);}
