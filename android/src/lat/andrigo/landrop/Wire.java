package lat.andrigo.landrop;

import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.security.cert.CertificateException;
import java.security.cert.X509Certificate;
import java.util.Arrays;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;
import javax.net.ssl.HttpsURLConnection;
import javax.net.ssl.SSLContext;
import javax.net.ssl.TrustManager;
import javax.net.ssl.X509TrustManager;

/**
 * A ligacao cifrada com o PC. Primeiro ele prova, sem que a chave do QR code viaje, qual e o certificado dele; dai em
 * diante tudo vai por TLS, e so com aquele certificado. Nunca ha volta para uma ligacao aberta. So Java comum.
 */
final class Wire {
    private final String base;
    private final SSLContext tls;
    private final Only only;

    private Wire(String base, Only only) throws GeneralSecurityException {
        this.base = base;
        this.only = only;
        tls = SSLContext.getInstance("TLS");
        tls.init(null, new TrustManager[] { only }, null);
    }

    /** A impressao do certificado do PC. */
    byte[] print() { return only.print; }

    /** Para o primeiro encontro (Meet.java): aceita o certificado que vier e, dai em diante, so ele. Quem confere e a pessoa, pelo codigo. */
    static Wire meet(String host, int secure) throws IOException {
        try { return new Wire("https://" + host + ":" + secure, new Only(null)); }
        catch (GeneralSecurityException e) { throw new IOException(e); }
    }

    /** Lanca IOException se ninguem atende ali ou se quem atende nao conhece a chave. */
    static Wire open(String place, String key, String id) throws IOException {
        byte[] nonce = new byte[16];
        new SecureRandom().nextBytes(nonce);
        HttpURLConnection c = (HttpURLConnection) new URL("http://" + place + "/prova/" + hex(nonce) + (id.isEmpty() ? "" : "/" + id)).openConnection();
        c.setConnectTimeout(2500);
        c.setReadTimeout(5000);
        c.setInstanceFollowRedirects(false);
        byte[] b = new byte[2 + 32 + 32 + 1]; // porta, impressao do certificado, prova; o byte a mais denuncia sobra
        int n = 0;
        try {
            int code = c.getResponseCode();
            if (code == 404) throw new Stranger(); // o PC nao conhece este aparelho
            if (code != 200) throw new IOException("sem prova");
            try (InputStream in = c.getInputStream()) { for (int r; n < b.length && (r = in.read(b, n, b.length - n)) > 0; ) n += r; }
        } finally { c.disconnect(); }
        if (n != b.length - 1) throw new IOException("prova invalida");
        byte[] said = Arrays.copyOf(b, 34), print = Arrays.copyOfRange(b, 2, 34), proof = Arrays.copyOfRange(b, 34, 66);
        try {
            Mac mac = Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(key.getBytes(StandardCharsets.UTF_8), "HmacSHA256"));
            mac.update("landrop-certificado".getBytes(StandardCharsets.US_ASCII));
            mac.update(nonce);
            if (!MessageDigest.isEqual(mac.doFinal(said), proof)) throw new Stranger();
            int port = (b[0] & 255) << 8 | b[1] & 255;
            return new Wire("https://" + place.substring(0, place.indexOf(':')) + ":" + port, new Only(print));
        } catch (GeneralSecurityException e) { throw new IOException(e); }
    }

    /** Atendeu, mas nao conhece a chave: codigo trocado no PC, ou nem e ele. */
    static final class Stranger extends IOException { }

    HttpURLConnection connect(String path) throws IOException {
        HttpsURLConnection c = (HttpsURLConnection) new URL(base + path).openConnection();
        c.setSSLSocketFactory(tls.getSocketFactory());
        c.setHostnameVerifier((host, session) -> true); // quem vale e o certificado exato, conferido abaixo, nao o nome
        return c;
    }

    /** Aceita um certificado so. */
    private static final class Only implements X509TrustManager {
        private volatile byte[] print;
        Only(byte[] print) { this.print = print; }

        @Override public synchronized void checkServerTrusted(X509Certificate[] chain, String how) throws CertificateException {
            try {
                byte[] given = MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded());
                if (print == null) print = given;
                if (MessageDigest.isEqual(given, print)) return;
            } catch (GeneralSecurityException e) { throw new CertificateException(e); }
            throw new CertificateException("nao e o certificado do PC");
        }

        @Override public void checkClientTrusted(X509Certificate[] chain, String how) throws CertificateException { throw new CertificateException(); }
        @Override public X509Certificate[] getAcceptedIssuers() { return new X509Certificate[0]; }
    }

    static String hex(byte[] b) {
        StringBuilder s = new StringBuilder();
        for (byte x : b) s.append(Character.forDigit(x >> 4 & 15, 16)).append(Character.forDigit(x & 15, 16));
        return s.toString();
    }
}
