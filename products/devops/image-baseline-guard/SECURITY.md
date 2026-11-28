# Security

The tool only reads a bounded regular file and never executes Docker or shell commands. Its findings are incomplete by design: it cannot establish that an image is secure. Keep build secrets out of Docker build arguments and contexts, and run independent image/dependency scanners.
