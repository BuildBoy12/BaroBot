"""OpenSSH forced command. Root binds each key to one immutable socket name."""

import os
import re
import socket
import sys


def forward(name, source):
    if not re.fullmatch(r"[a-z][a-z0-9-]{0,19}", name) or os.getenv("SSH_ORIGINAL_COMMAND"):
        raise ValueError("Unexpected SSH command")
    packet = source.readline(4097)
    if len(packet) > 4096 or not packet.endswith(b"\n"):
        raise ValueError("Invalid frame")
    with socket.socket(socket.AF_UNIX) as link:
        link.settimeout(8)
        link.connect("/run/barohost/" + name + ".sock")
        link.sendall(packet)
        with link.makefile("rb") as response:
            result = response.readline(1025)
            if len(result) > 1024 or not result.endswith(b"\n"):
                raise ValueError("Invalid response")
            return result


if __name__ == "__main__":
    try:
        sys.stdout.buffer.write(forward(sys.argv[1], sys.stdin.buffer))
    except (IndexError, OSError, ValueError):
        sys.exit(1)
