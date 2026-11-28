# Troubleshooting

- `Dockerfile must be a regular non-symlink file`: pass the checked-in file itself, not a link.
- `base-image-pin`: use an explicit version; consider a digest and planned update process.
- `user-not-set` / `non-root-user`: add a least-privileged runtime `USER` appropriate for the image.
- Static findings need human review; the tool does not build or execute the image.
