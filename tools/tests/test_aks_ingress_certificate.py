"""Exercise the AKS certificate preflight with locally generated certificates."""

from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory
import time
import unittest


CHECKER = Path(__file__).resolve().parents[2] / "scripts/azure/check-aks-ingress-certificate.sh"
HOSTS = ("marketplace.example.com", "api.example.com")
CERTIFICATE_EXTENSIONS = f"subjectAltName=DNS:{HOSTS[0]},DNS:{HOSTS[1]}"


@unittest.skipUnless(shutil.which("openssl"), "OpenSSL is required for certificate fixtures")
class AksIngressCertificateTests(unittest.TestCase):
    def generate_certificate(self, *, days=5, extensions=CERTIFICATE_EXTENSIONS):
        with TemporaryDirectory() as directory:
            key = Path(directory) / "test-key.pem"
            certificate = Path(directory) / "test-cert.pem"
            command = ["openssl", "req", "-new", "-x509", "-nodes", "-newkey", "rsa:2048",
                       "-days", str(days), "-subj", f"/CN={HOSTS[0]}", "-keyout", str(key),
                       "-out", str(certificate)]
            if extensions:
                command.extend(("-addext", extensions))
            subprocess.run(command, check=True, capture_output=True)
            return certificate.read_bytes()

    def check_certificate(self, certificate):
        return subprocess.run(["bash", str(CHECKER), *HOSTS], input=certificate, capture_output=True)

    def test_certificate_covers_both_hosts(self):
        self.assertEqual(self.check_certificate(self.generate_certificate()).returncode, 0)

    def test_hostname_mismatch_is_rejected(self):
        for hostname in HOSTS:
            with self.subTest(hostname=hostname):
                result = self.check_certificate(self.generate_certificate(extensions=f"subjectAltName=DNS:{hostname}"))
                self.assertEqual(result.returncode, 1)
                self.assertIn(b"must cover both approved marketplace hostnames", result.stderr)

    def test_cn_only_certificate_is_rejected(self):
        result = self.check_certificate(self.generate_certificate(extensions=None))
        self.assertEqual(result.returncode, 1)
        self.assertIn(b"must contain a DNS subject alternative name", result.stderr)

    def test_certificate_approaching_expiry_is_rejected(self):
        certificate = self.generate_certificate(days=1)
        # OpenSSL certificate timestamps have second precision.
        time.sleep(1.1)
        result = self.check_certificate(certificate)
        self.assertEqual(result.returncode, 1)
        self.assertIn(b"valid for at least 24 more hours", result.stderr)


if __name__ == "__main__":
    unittest.main()
