// Minimal stand-in for Atian CoD Tools' includes_shared.hpp - only what decrypt.cpp uses.
#pragma once
#include <cstdint>
typedef uint8_t byte;
#define ROTL8(v, n) (uint8_t)(((uint8_t)(v) << ((n) & 7)) | ((uint8_t)(v) >> (8 - ((n) & 7))))
#define ROTR8(v, n) (uint8_t)(((uint8_t)(v) >> ((n) & 7)) | ((uint8_t)(v) << (8 - ((n) & 7))))
#define ROTL16(v, n) (uint16_t)(((uint16_t)(v) << ((n) & 15)) | ((uint16_t)(v) >> (16 - ((n) & 15))))
#define ROTR16(v, n) (uint16_t)(((uint16_t)(v) >> ((n) & 15)) | ((uint16_t)(v) << (16 - ((n) & 15))))
#define B_LOBYTE(v) (uint8_t)((v) & 0xFFu)
#define B_HIBYTE(v) (uint8_t)(((v) >> 8) & 0xFFu)
#define B_LOWORD(v) (uint16_t)((v) & 0xFFFFu)
#define B_HIWORD(v) (uint16_t)(((v) >> 16) & 0xFFFFu)
#define B_LODWORD(v) (uint32_t)((v) & 0xFFFFFFFFu)
#define B_HIDWORD(v) (uint32_t)(((v) >> 32) & 0xFFFFFFFFu)
#define HIBYTE(v) B_HIBYTE(v)
