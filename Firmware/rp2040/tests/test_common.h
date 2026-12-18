#ifndef PERCY_TEST_COMMON_H
#define PERCY_TEST_COMMON_H
#include <stdio.h>
static int g_fail, g_pass;
#define CHECK(cond, ...) do { if (cond) g_pass++; else { g_fail++; printf("FAIL %s:%d: ", __FILE__, __LINE__); printf(__VA_ARGS__); printf("\n"); } } while (0)
#define DONE() (printf("%d passed, %d failed\n", g_pass, g_fail), g_fail ? 1 : 0)
#endif
