#pragma once
#include "vm.h"
// Edit returns 0 while waiting, 1 for a live preview, 2 to accept, -1 to cancel.
enum { CC_NAME_LIMIT=20, CC_EDIT_WAIT=0, CC_EDIT_PREVIEW=1, CC_EDIT_ACCEPT=2, CC_EDIT_CANCEL=-1 };
int cc_begin_name(CcString *title, CcString *value);
int cc_read_name(CcArray *output);
int cc_dialog_active(void);
