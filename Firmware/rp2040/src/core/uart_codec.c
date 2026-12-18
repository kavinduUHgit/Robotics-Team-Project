#include "uart_codec.h"

#include <string.h>

uint16_t crc16_ccitt(const uint8_t *data, size_t n, uint16_t crc) {
    for (size_t i = 0; i < n; i++) {
        crc ^= (uint16_t)data[i] << 8;
        for (int b = 0; b < 8; b++) crc = (crc & 0x8000) ? (uint16_t)((crc << 1) ^ 0x1021) : (uint16_t)(crc << 1);
    }
    return crc;
}

size_t cobs_encode(const uint8_t *in, size_t n, uint8_t *out) {
    size_t code_at = 0, o = 1;
    uint8_t code = 1;
    for (size_t i = 0; i < n; i++) {
        if (in[i] == 0) {
            out[code_at] = code;
            code_at = o++;
            code = 1;
        } else {
            out[o++] = in[i];
            if (++code == 0xFF) {
                out[code_at] = code;
                code_at = o++;
                code = 1;
            }
        }
    }
    out[code_at] = code;
    return o;
}

bool cobs_decode(const uint8_t *in, size_t n, uint8_t *out, size_t *out_n) {
    size_t i = 0, o = 0;
    while (i < n) {
        uint8_t code = in[i++];
        if (code == 0) return false;
        for (uint8_t k = 1; k < code; k++) {
            if (i >= n || in[i] == 0) return false;
            out[o++] = in[i++];
        }
        if (code != 0xFF && i < n) out[o++] = 0;
    }
    *out_n = o;
    return true;
}

size_t uart_encode(uint8_t id, uint8_t seq, const uint8_t *body, size_t len, uint8_t *out) {
    if (len > UART_MAX_BODY) return 0;
    uint8_t raw[UART_MAX_BODY + 4];
    raw[0] = id;
    raw[1] = seq;
    if (len) memcpy(raw + 2, body, len);
    uint16_t crc = crc16_ccitt(raw, len + 2, 0xFFFF);
    raw[len + 2] = (uint8_t)(crc >> 8);
    raw[len + 3] = (uint8_t)crc;
    size_t n = cobs_encode(raw, len + 4, out);
    out[n++] = 0;
    return n;
}

bool uart_decode(const uint8_t *frame, size_t n, uart_frame_t *out) {
    uint8_t raw[UART_MAX_FRAME];
    size_t m = 0;
    if (n == 0 || n > UART_MAX_FRAME || !cobs_decode(frame, n, raw, &m) || m < 4 || m - 4 > UART_MAX_BODY) return false;
    uint16_t crc = (uint16_t)((raw[m - 2] << 8) | raw[m - 1]);
    if (crc16_ccitt(raw, m - 2, 0xFFFF) != crc) return false;
    out->id = raw[0];
    out->seq = raw[1];
    out->len = m - 4;
    memcpy(out->body, raw + 2, out->len);
    return true;
}

void uart_reader_init(uart_reader_t *r) { memset(r, 0, sizeof(*r)); }

bool uart_reader_feed(uart_reader_t *r, uint8_t byte, uart_frame_t *out) {
    if (byte != 0) {
        if (r->n < sizeof(r->buf)) r->buf[r->n++] = byte;
        else { r->n = 0; r->dropped++; }   /* overlong: resync at the next 0x00 */
        return false;
    }
    bool ok = r->n > 0 && uart_decode(r->buf, r->n, out);
    if (!ok && r->n > 0) r->dropped++;
    r->n = 0;
    return ok;
}
