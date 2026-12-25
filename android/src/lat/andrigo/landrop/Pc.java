package lat.andrigo.landrop;

import android.content.Context;
import android.content.SharedPreferences;
import android.net.Uri;
import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.nio.charset.StandardCharsets;

/** O computador conectado: onde ele esta e a chave do QR code. */
final class Pc {
    interface Progress { void at(int percent); }

    /** O PC respondeu, mas recusou. */
    static final class Refused extends IOException {
        final int code;
        Refused(int code) { super("HTTP " + code); this.code = code; }
    }

    final String key;
    String place;
    /** A versao do app de Android que o PC tem para oferecer; 0 se nenhuma. */
    volatile int app;
    String name;
    volatile int color;
    private Wire wire;
    private volatile HttpURLConnection open;
    private volatile boolean stopped;

    private Pc(String place, String key, String name, int color) { this.place = place; this.key = key; this.name = name; this.color = color; }

    static Pc saved(Context c) {
        SharedPreferences p = prefs(c);
        String place = p.getString("lugar", null), key = p.getString("chave", null);
        return place == null || key == null ? null : new Pc(place, key, p.getString("nome", "PC"), color(c));
    }

    void save(Context c) { prefs(c).edit().putString("lugar", place).putString("chave", key).putString("nome", name).putInt("cor", color).apply(); }

    static final int BLUE = 0xFF0A6FE0;

    /** A cor de destaque escolhida nos Ajustes do PC. */
    static int color(Context c) { return prefs(c).getInt("cor", BLUE); }

    /** true so na primeira vez que esta versao aparece. */
    static boolean tellOnce(Context c, int version) {
        if (prefs(c).getInt("avisada", 0) >= version) return false;
        prefs(c).edit().putInt("avisada", version).apply();
        return true;
    }

    static void forget(Context c) { prefs(c).edit().clear().apply(); }

    private static SharedPreferences prefs(Context c) { return c.getSharedPreferences("pc", Context.MODE_PRIVATE); }

    /** landrop://endereco:porta/chave. Qualquer site pode abrir esse link: so vale endereco de rede local. */
    static Pc from(Uri link) {
        if (link == null || !"landrop".equals(link.getScheme()) || link.getHost() == null || link.getPath() == null) return null;
        String host = link.getHost(), key = link.getPath().replace("/", "");
        int port = link.getPort();
        if (!local(host) || port < 1024 || port > 65535 || !key.matches("[0-9a-f]{32}")) return null;
        return new Pc(host + ":" + port, key, "PC", BLUE);
    }

    static boolean local(String host) {
        if (!host.matches("\\d{1,3}(\\.\\d{1,3}){3}")) return false;
        String[] s = host.split("\\.");
        int[] n = new int[4];
        for (int i = 0; i < 4; i++) if ((n[i] = Integer.parseInt(s[i])) > 255) return false;
        return n[0] == 10 || n[0] == 192 && n[1] == 168 || n[0] == 172 && n[1] >= 16 && n[1] <= 31;
    }

    void hello() throws IOException {
        wire = Wire.open(place, key);
        HttpURLConnection c = connect("/api/ola");
        try {
            check(c);
            byte[] b = new byte[64];
            int n = 0, r;
            try (InputStream in = c.getInputStream()) { while (n < b.length && (r = in.read(b, n, b.length - n)) > 0) n += r; }
            name = new String(b, 0, n, StandardCharsets.UTF_8).trim();
        } finally { c.disconnect(); }
    }

    /** Confere se o PC atende no endereco guardado. Se nao, procura na rede e guarda o novo. */
    void reach(Context c) throws IOException {
        boolean stranger = false;
        try { hello(); return; }
        catch (Wire.Stranger e) { stranger = true; } // outro aparelho pode ter ficado com o endereco antigo
        catch (IOException ignored) { }
        String found = Finder.find(key, Finder.everywhere(), port());
        if (found != null && local(found.substring(0, found.indexOf(':')))) place = found;
        else if (stranger) throw new Refused(401);
        hello();
        save(c);
    }

    private int port() { return Integer.parseInt(place.substring(place.indexOf(':') + 1)); }

    /** Baixa o app que o PC oferece. */
    void app(java.io.File to) throws IOException {
        HttpURLConnection c = connect("/landrop.apk");
        try {
            check(c);
            try (InputStream in = c.getInputStream(); OutputStream out = new java.io.FileOutputStream(to)) {
                byte[] b = new byte[1 << 16];
                long all = 0;
                for (int n; (n = in.read(b)) > 0; ) {
                    if ((all += n) > 50_000_000) throw new IOException("grande demais");
                    out.write(b, 0, n);
                }
            }
        } finally { c.disconnect(); }
    }

    void text(String text) throws IOException {
        byte[] b = text.getBytes(StandardCharsets.UTF_8);
        post("/api/texto", null, new ByteArrayInputStream(b), b.length, p -> { });
    }

    void file(String fileName, InputStream in, long size, Progress progress) throws IOException {
        post("/api/arquivo", fileName, in, size, progress);
    }

    /** Vale tambem para o que ainda nao comecou. */
    void stop() {
        stopped = true;
        HttpURLConnection c = open;
        if (c != null) new Thread(c::disconnect).start();
    }

    private void post(String path, String fileName, InputStream in, long size, Progress progress) throws IOException {
        HttpURLConnection c = connect(path);
        open = c;
        try {
            if (stopped) throw new IOException("cancelado");
            c.setRequestMethod("POST");
            c.setDoOutput(true);
            c.setFixedLengthStreamingMode(size);
            c.setRequestProperty("Content-Type", "application/octet-stream");
            if (fileName != null) c.setRequestProperty("X-Nome", Uri.encode(fileName));
            try (OutputStream out = c.getOutputStream()) {
                byte[] b = new byte[1 << 16];
                long sent = 0;
                int shown = -1;
                for (int n; (n = in.read(b)) > 0; ) {
                    if (stopped) throw new IOException("cancelado");
                    out.write(b, 0, n);
                    sent += n;
                    int p = (int) (sent * 100 / Math.max(1, size));
                    if (p != shown) progress.at(shown = p);
                }
            } catch (IOException e) {
                // O PC pode recusar antes do fim (sem espaco, por exemplo): a resposta explica melhor que a queda.
                if (!stopped) try { check(c); } catch (Refused r) { throw r; } catch (IOException ignored) { }
                throw e;
            }
            check(c);
        } finally { open = null; c.disconnect(); }
    }

    private HttpURLConnection connect(String path) throws IOException {
        HttpURLConnection c = wire.connect(path);
        c.setConnectTimeout(2500);
        c.setReadTimeout(60000);
        c.setInstanceFollowRedirects(false);
        c.setRequestProperty("X-Chave", key);
        return c;
    }

    private void check(HttpURLConnection c) throws IOException {
        int code = c.getResponseCode();
        if (code != 200) throw new Refused(code);
        app = c.getHeaderFieldInt("X-App", 0);
        String cor = c.getHeaderField("X-Cor");
        if (cor != null && cor.matches("#[0-9a-f]{6}")) color = 0xFF000000 | Integer.parseInt(cor.substring(1), 16);
    }
}
