/* Pi <-> RP2040 UART framing: COBS(id | seq | body | crc16_be) 0x00, CRC-16/CCITT-FALSE. docs/firmware_protocol.md */
#ifndef PERCY_UART_CODEC_H
#define PERCY_UART_CODEC_H
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#define UART_MAX_BODY 250
#define UART_MAX_FRAME (UART_MAX_BODY + 4 + UART_MAX_BODY / 254 + 3)

enum uart_msg_id {
    MSG_HEARTBEAT = 0x01, MSG_DRIVE_VELOCITY = 0x10, MSG_NECK_POSE = 0x11, MSG_ESTOP = 0x12, MSG_LED_SET = 0x13,
    MSG_CONFIG_SET = 0x14, MSG_TELEMETRY = 0x20, MSG_SAFETY_EVENT = 0x21, MSG_SERVO_STATE = 0x22,
    MSG_SENSORS_CLIFF = 0x23, MSG_ACK = 0x7F,
};

typedef struct {
    uint8_t id, seq;
    uint8_t body[UART_MAX_BODY];
    size_t len;
} uart_frame_t;

uint16_t crc16_ccitt(const uint8_t *data, size_t n, uint16_t crc);
size_t cobs_encode(const uint8_t *in, size_t n, uint8_t *out);             /* no trailing 0x00 */
bool cobs_decode(const uint8_t *in, size_t n, uint8_t *out, size_t *out_n);  /* in excludes the 0x00 */

/* Encode a full wire frame (with trailing 0x00) into out; returns bytes written, 0 if body too long. */
size_t uart_encode(uint8_t id, uint8_t seq, const uint8_t *body, size_t len, uint8_t *out);
/* Decode one frame (without the trailing 0x00). False on bad COBS, short frame or CRC mismatch. */
bool uart_decode(const uint8_t *frame, size_t n, uart_frame_t *out);

/* Byte-at-a-time reader: feed bytes; returns true when *out holds a valid frame. Counts drops. */
typedef struct {
    uint8_t buf[UART_MAX_FRAME];
    size_t n;
    uint32_t dropped;
} uart_reader_t;
void uart_reader_init(uart_reader_t *r);
bool uart_reader_feed(uart_reader_t *r, uint8_t byte, uart_frame_t *out);

#endif
