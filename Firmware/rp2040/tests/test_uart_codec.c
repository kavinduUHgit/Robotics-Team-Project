/* The C codec against the shared golden vectors (Protocol/uart_vectors.json), like the C# and Python suites. */
#include <stdlib.h>
#include <string.h>

#include "../src/core/uart_codec.h"
#include "test_common.h"

static char *slurp(const char *path) {
    FILE *f = fopen(path, "rb");
    if (!f) return NULL;
    fseek(f, 0, SEEK_END);
    long n = ftell(f);
    fseek(f, 0, SEEK_SET);
    char *s = malloc((size_t)n + 1);
    if (fread(s, 1, (size_t)n, f) != (size_t)n) { fclose(f); free(s); return NULL; }
    s[n] = 0;
    fclose(f);
    return s;
}

/* Minimal extraction for this file's flat format: the value after "key": in the current object. */
static const char *field(const char *p, const char *key) {
    char pat[32];
    snprintf(pat, sizeof pat, "\"%s\":", key);
    const char *q = strstr(p, pat);
    if (!q) return NULL;
    q += strlen(pat);
    while (*q == ' ') q++;
    return q;
}

static size_t hex(const char *q, uint8_t *out) {   /* q points at the opening quote */
    size_t n = 0;
    for (q++; q[0] && q[0] != '"'; q += 2) {
        unsigned v;
        sscanf(q, "%2x", &v);
        out[n++] = (uint8_t)v;
    }
    return n;
}

int main(int argc, char **argv) {
    const char *path = argc > 1 ? argv[1] : "../../Protocol/uart_vectors.json";
    char *json = slurp(path);
    if (!json) { printf("cannot read %s\n", path); return 2; }

    const uint8_t check[] = "123456789";
    CHECK(crc16_ccitt(check, 9, 0xFFFF) == 0x29B1, "crc check value");

    int vectors = 0;
    for (const char *p = strstr(json, "\"vectors\""); p && (p = strstr(p, "{")); p++) {
        const char *end = strchr(p, '}');
        const char *name = field(p, "name"), *idq = field(p, "id"), *seqq = field(p, "seq"), *bq = field(p, "body"), *fq = field(p, "frame");
        if (!name || !idq || !fq || fq > end) break;
        uint8_t body[300], want[600], got[600];
        size_t blen = hex(bq, body), flen = hex(fq, want);
        int id = atoi(idq), seq = atoi(seqq);
        size_t n = uart_encode((uint8_t)id, (uint8_t)seq, body, blen, got);
        char nm[40] = {0};
        sscanf(name, "\"%39[^\"]", nm);
        CHECK(n == flen && memcmp(got, want, n) == 0, "encode %s", nm);
        uart_frame_t fr;
        CHECK(uart_decode(want, flen - 1, &fr) && fr.id == id && fr.seq == seq && fr.len == blen && memcmp(fr.body, body, blen) == 0,
              "decode %s", nm);
        uart_reader_t r;
        uart_reader_init(&r);
        int frames = 0;
        for (size_t i = 0; i < flen; i++) frames += uart_reader_feed(&r, want[i], &fr);
        CHECK(frames == 1 && r.dropped == 0, "reader %s", nm);
        vectors++;
        p = end;
    }
    CHECK(vectors >= 8, "found %d vectors", vectors);

    /* Corruption is dropped, and the reader resyncs on the next 0x00. */
    uint8_t buf[64];
    size_t n = uart_encode(0x10, 7, (const uint8_t *)"\x96\x00\x00\x00\x00", 5, buf);
    buf[2] ^= 0x40;
    uart_frame_t fr;
    uart_reader_t r;
    uart_reader_init(&r);
    int ok = 0;
    for (size_t i = 0; i < n; i++) ok += uart_reader_feed(&r, buf[i], &fr);
    CHECK(ok == 0 && r.dropped == 1, "bad CRC dropped");
    n = uart_encode(0x01, 8, NULL, 0, buf);
    for (size_t i = 0; i < n; i++) ok += uart_reader_feed(&r, buf[i], &fr);
    CHECK(ok == 1 && fr.id == 0x01, "resync after a bad frame");
    free(json);
    return DONE();
}
