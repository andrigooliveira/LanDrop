package lat.andrigo.landrop;

import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.Arrays;

/**
 * O primeiro encontro com um PC achado pela busca, sem QR code. Os dois lados mostram um numero tirado do certificado que
 * este celular viu e de dois sorteios. Se houver alguem no meio, os numeros saem diferentes. O outro lado, com a
 * explicacao completa, e Meeting.cs. So Java comum.
 */
final class Meet {
    static final class No extends IOException {
        final int code;
        No(int code) { super("HTTP " + code); this.code = code; }
    }

    private final Wire wire;
    private final String id;
    /** Os seis digitos para comparar com a tela do PC. */
    final String code;
    private volatile boolean left;

    Meet(String host, int secure, String kind, String name) throws IOException {
        wire = Wire.meet(host, secure);
        byte[] mine = new byte[16];
        new SecureRandom().nextBytes(mine);
        // Primeiro so o compromisso: o sorteio sai daqui depois que o PC mostrou o dele.
        byte[] got = post("/encontro", join(sha("landrop-compromisso", mine), (kind + "\n" + name).getBytes(StandardCharsets.UTF_8)));
        if (got.length != 48) throw new IOException("resposta estranha");
        id = new String(got, 0, 32, StandardCharsets.US_ASCII);
        if (!id.matches("[0-9a-f]{32}")) throw new IOException("resposta estranha");
        post("/encontro/" + id, mine);
        code = code(wire.print(), mine, Arrays.copyOfRange(got, 32, 48));
    }

    static String code(byte[] print, byte[] phone, byte[] pc) throws IOException {
        byte[] h = sha("landrop-codigo", print, phone, pc);
        long n = (h[0] & 255L) << 24 | (h[1] & 255L) << 16 | (h[2] & 255L) << 8 | h[3] & 255L;
        return String.format(java.util.Locale.ROOT, "%06d", n % 1_000_000);
    }

    byte[] print() { return wire.print(); }

    /** Espera a pessoa responder no PC. Devolve o numero deste aparelho e a chave dele. */
    String[] join() throws IOException {
        while (true) {
            if (left) throw new IOException("cancelado");
            HttpURLConnection c = wire.connect("/encontro/" + id);
            c.setConnectTimeout(2500);
            c.setReadTimeout(30000);
            try {
                int code = c.getResponseCode();
                if (code == 204) continue;
                if (code != 200) throw new No(code);
                String[] said = Finder.text(c.getInputStream(), 256).split("\n");
                if (said.length != 2 || !said[0].matches("[0-9a-f]{16}") || !said[1].matches("[0-9a-f]{32}")) throw new IOException("resposta estranha");
                return said;
            } finally { c.disconnect(); }
        }
    }

    void leave() {
        left = true;
        try { post("/encontro/" + id + "/sair", new byte[] { 1 }); } catch (IOException ignored) { } // o pedido vence sozinho
    }

    private byte[] post(String path, byte[] body) throws IOException {
        HttpURLConnection c = wire.connect(path);
        c.setConnectTimeout(2500);
        c.setReadTimeout(8000);
        c.setInstanceFollowRedirects(false);
        try {
            c.setRequestMethod("POST");
            c.setDoOutput(true);
            c.setFixedLengthStreamingMode(body.length);
            c.setRequestProperty("Content-Type", "application/octet-stream");
            try (OutputStream out = c.getOutputStream()) { out.write(body); }
            if (c.getResponseCode() != 200) throw new No(c.getResponseCode());
            byte[] b = new byte[64];
            int n = 0;
            try (InputStream in = c.getInputStream()) { for (int r; n < b.length && (r = in.read(b, n, b.length - n)) > 0; ) n += r; }
            return Arrays.copyOf(b, n);
        } finally { c.disconnect(); }
    }

    private static byte[] sha(String what, byte[]... parts) throws IOException {
        try {
            MessageDigest d = MessageDigest.getInstance("SHA-256");
            d.update(what.getBytes(StandardCharsets.US_ASCII));
            for (byte[] p : parts) d.update(p);
            return d.digest();
        } catch (GeneralSecurityException e) { throw new IOException(e); }
    }

    private static byte[] join(byte[] a, byte[] b) {
        byte[] all = Arrays.copyOf(a, a.length + b.length);
        System.arraycopy(b, 0, all, a.length, b.length);
        return all;
    }
}
