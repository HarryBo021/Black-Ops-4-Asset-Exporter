// bo4decrypt.dll - the exporter's way into Black Ops 4's encrypted strings (localize entries etc.).
#include "bo4decrypt_shared.hpp"
#include "decrypt.hpp"

// Decrypts a BO4 string in place. buf holds the raw bytes as stored (encrypted strings start with 0x80..0xBF).
// Returns the offset of the plain text inside buf (0 when the string wasn't encrypted).
extern "C" __declspec(dllexport) int Bo4DecryptString(char* buf)
{
    if (!buf) return -1;
    char* r = decrypt::DecryptString(buf);
    return r ? (int)(r - buf) : -1;
}
