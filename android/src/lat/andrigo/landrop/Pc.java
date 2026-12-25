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
import java.util.ArrayList;
import java.util.List;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** Um PC conhecido: onde ele esta e a chave que ele deu a este aparelho. */
final class Pc {
    interface Progress { void at(int percent); }

    /** O PC respondeu, mas recusou. */
    static final class Refused extends IOException {
        final int code;
        Refused(int code) { super("HTTP " + code); this.code = code; }
    }

    String key, place;
    /** Como o PC conhece este aparelho; vazio ate trocar a chave do QR code por uma propria. */
    String id;
    /** O comeco da impressao do certificado: diz qual PC e, mesmo que mude de nome ou endereco. */
    String print;
    /** "notebook" ou "mesa". */
    String kind;
    /** A versao do app de Android que o PC tem para oferecer; 0 se nenhuma. */
    volatile int app;
    String name;
    volatile int color;
    private Wire wire;
    private volatile HttpURLConnection open;
    private volatile boolean stopped;

    private Pc(String place, String key, String id, String print, String kind, String name, int color) {
        this.place = place; this.key = key; this.id = id; this.print = print; this.kind = kind; this.name = name; this.color = color;
    }

    /** Um PC que acabou de aceitar este aparelho (Meet.java). */
    static Pc met(Finder.Found f, String id, String key) { return new Pc(f.place, key, id, "", f.kind, f.name, BLUE); }

    /** O PC em uso, ou null. */
    static Pc saved(Context c) {
        List<Pc> all = all(c);
        String now = prefs(c).getString("atual", "");
        for (Pc p : all) if (p.key.equals(now)) return p;
        return all.isEmpty() ? null : all.get(0);
    }

    static synchronized List<Pc> all(Context c) {
        List<Pc> all = new ArrayList<>();
        SharedPreferences p = prefs(c);
        String old = p.getString("lugar", null), key = p.getString("chave", null);
        if (old != null && key != null) { // ate a 0.2.1 havia um PC so
            all.add(new Pc(old, key, "", "", "mesa", p.getString("nome", "PC"), p.getInt("cor", BLUE)));
            write(c, all, key);
            p.edit().remove("lugar").remove("chave").remove("nome").remove("cor").apply();
            return all;
        }
        try {
            JSONArray list = new JSONArray(p.getString("pcs", "[]"));
            for (int i = 0; i < list.length(); i++) {
                JSONObject o = list.getJSONObject(i);
                all.add(new Pc(o.getString("lugar"), o.getString("chave"), o.getString("id"), o.getString("impressao"), o.getString("tipo"), o.getString("nome"), o.getInt("cor")));
            }
        } catch (JSONException ignored) { }
        return all;
    }

    private static void write(Context c, List<Pc> all, String now) {
        JSONArray list = new JSONArray();
        try {
            for (Pc p : all) list.put(new JSONObject().put("lugar", p.place).put("chave", p.key).put("id", p.id).put("impressao", p.print).put("tipo", p.kind).put("nome", p.name).put("cor", p.color));
        } catch (JSONException ignored) { }
        prefs(c).edit().putString("pcs", list.toString()).putString("atual", now).commit();
    }

    /** Um PC novo entra na lista e passa a ser o usado. Se ja estava nela, troca. */
    void add(Context c) {
        Pc before = null;
        synchronized (Pc.class) {
            List<Pc> all = all(c);
            for (Pc p : all) if (!p.key.equals(key) && !p.print.isEmpty() && p.print.equals(print)) before = p;
            Pc old = before;
            all.removeIf(p -> p.key.equals(key) || p == old);
            all.add(0, this);
            write(c, all, key);
        }
        if (before != null && !before.id.isEmpty() && !before.id.equals(id)) before.leave(); // senao o PC mostraria este celular duas vezes
    }

    /** Guarda o que mudou. Se a pessoa o esqueceu nesse meio tempo, nao volta. */
    void save(Context c) {
        synchronized (Pc.class) {
            List<Pc> all = all(c);
            for (int i = 0; i < all.size(); i++) if (all.get(i).key.equals(key)) { all.set(i, this); write(c, all, prefs(c).getString("atual", "")); return; }
        }
    }

    void use(Context c) { synchronized (Pc.class) { write(c, all(c), key); } }

    void forget(Context c) {
        synchronized (Pc.class) {
            List<Pc> all = all(c);
            all.removeIf(p -> p.key.equals(key));
            String now = prefs(c).getString("atual", "");
            write(c, all, now.equals(key) && !all.isEmpty() ? all.get(0).key : now);
        }
        if (!id.isEmpty()) leave();
    }

    /** Avisa o PC, se ele estiver ao alcance, para sair da lista dele. */
    private void leave() {
        new Thread(() -> {
            try { wire = Wire.open(place, key, id); post("/api/sair", null, new ByteArrayInputStream(new byte[1]), 1, p -> { }); }
            catch (IOException ignored) { } // la da para remover a mao
        }).start();
    }

    static final int BLUE = 0xFF0A6FE0;

    /** A cor de destaque escolhida nos Ajustes do PC. */
    static int color(Context c) { Pc p = saved(c); return p == null ? BLUE : p.color; }

    /** true so na primeira vez que esta versao aparece. */
    static boolean tellOnce(Context c, int version) {
        if (prefs(c).getInt("avisada", 0) >= version) return false;
        prefs(c).edit().putInt("avisada", version).apply();
        return true;
    }

    private static SharedPreferences prefs(Context c) { return c.getSharedPreferences("pc", Context.MODE_PRIVATE); }

    /** landrop://endereco:porta/chave. Qualquer site pode abrir esse link: so vale endereco de rede local. */
    static Pc from(Uri link) {
        if (link == null || !"landrop".equals(link.getScheme()) || link.getHost() == null || link.getPath() == null) return null;
        String host = link.getHost(), key = link.getPath().replace("/", "");
        int port = link.getPort();
        if (!local(host) || port < 1024 || port > 65535 || !key.matches("[0-9a-f]{32}")) return null;
        return new Pc(host + ":" + port, key, "", "", "mesa", "PC", BLUE);
    }

    static boolean local(String host) {
        if (!host.matches("\\d{1,3}(\\.\\d{1,3}){3}")) return false;
        String[] s = host.split("\\.");
        int[] n = new int[4];
        for (int i = 0; i < 4; i++) if ((n[i] = Integer.parseInt(s[i])) > 255) return false;
        return n[0] == 10 || n[0] == 192 && n[1] == 168 || n[0] == 172 && n[1] >= 16 && n[1] <= 31;
    }

    void hello() throws IOException {
        wire = Wire.open(place, key, id);
        print = Wire.hex(java.util.Arrays.copyOf(wire.print(), 8));
        HttpURLConnection c = connect("/api/ola");
        try {
            check(c);
            name = Finder.clean(Finder.text(c.getInputStream(), 256));
        } finally { c.disconnect(); }
    }

    /** Confere se o PC atende no endereco guardado. Se nao, procura na rede e guarda o novo. */
    void reach(Context c) throws IOException {
        IOException why;
        try { hello(); enlist(c); return; }
        catch (IOException e) { why = e; }
        String[] found = { null };
        boolean[] known = { false };
        String was = place;
        Finder.search(port(), f -> {
            if (f.place.equals(was) || !local(f.place.substring(0, f.place.indexOf(':')))) return false;
            try { Wire.open(f.place, key, id); } catch (IOException e) { return false; } // outro PC
            synchronized (found) { found[0] = f.place; }
            return true;
        });
        synchronized (found) { if (found[0] != null) { place = found[0]; hello(); save(c); enlist(c); return; } }
        if (why instanceof Wire.Stranger) throw new Refused(401); // atendeu, mas nao nos conhece mais
        throw why;
    }

    /** Quem leu o QR code troca a chave geral por uma so deste aparelho. PCs com versao antiga nao sabem fazer isso. */
    void enlist(Context c) throws IOException {
        if (!id.isEmpty()) return;
        synchronized (ENLIST) {
            for (Pc p : all(c)) if (!p.id.isEmpty() && p.print.equals(print)) { key = p.key; id = p.id; wire = Wire.open(place, key, id); return; } // outra tela ja trocou
            String[] got;
            HttpURLConnection h = connect("/api/aparelho");
            try {
                byte[] me = (Me.kind(c) + "\n" + Me.name(c)).getBytes(StandardCharsets.UTF_8);
                h.setRequestMethod("POST");
                h.setDoOutput(true);
                h.setFixedLengthStreamingMode(me.length);
                h.setRequestProperty("Content-Type", "application/octet-stream");
                try (OutputStream o = h.getOutputStream()) { o.write(me); }
                if (h.getResponseCode() == 404) return;
                check(h);
                got = Finder.text(h.getInputStream(), 256).split("\n");
            } finally { h.disconnect(); }
            if (got.length != 2 || !got[0].matches("[0-9a-f]{16}") || !got[1].matches("[0-9a-f]{32}")) return;
            String old = key;
            synchronized (Pc.class) {
                List<Pc> all = all(c);
                String now = prefs(c).getString("atual", "");
                id = got[0];
                key = got[1];
                for (int i = 0; i < all.size(); i++) if (all.get(i).key.equals(old)) all.set(i, this);
                write(c, all, now.equals(old) ? key : now);
            }
            wire = Wire.open(place, key, id);
        }
    }

    private static final Object ENLIST = new Object();

    // ---- Do PC para o celular ----

    /** O que o PC separou para este aparelho: numero e nome. Espera uns 20 s se nao houver nada. */
    List<String[]> waiting() throws IOException {
        List<String[]> all = new ArrayList<>();
        HttpURLConnection c = connect("/api/saida");
        open = c;
        try {
            if (stopped) throw new IOException("cancelado");
            if (c.getResponseCode() == 204) return all;
            check(c);
            for (String line : Finder.text(c.getInputStream(), 1 << 16).split("\n")) {
                String[] s = line.split(" ", 2);
                if (s.length == 2 && s[0].matches("[0-9a-f]{16}")) all.add(s);
            }
            return all;
        } finally { open = null; c.disconnect(); }
    }

    void fetch(String parcel, OutputStream to, Progress progress) throws IOException {
        HttpURLConnection c = connect("/api/saida/" + parcel);
        try {
            check(c);
            long size = c.getContentLengthLong(), got = 0;
            int shown = -1;
            byte[] b = new byte[1 << 16];
            try (InputStream in = c.getInputStream()) {
                for (int n; (n = in.read(b)) > 0; ) {
                    to.write(b, 0, n);
                    got += n;
                    int p = (int) (got * 100 / Math.max(1, size));
                    if (p != shown) progress.at(shown = p);
                }
            }
            if (got != size) throw new IOException("chegou incompleto");
        } finally { c.disconnect(); }
    }

    void finish(String parcel, boolean ok) throws IOException {
        post("/api/saida/" + parcel + (ok ? "/ok" : "/erro"), null, new ByteArrayInputStream(new byte[1]), 1, p -> { });
    }

    private int port() { return Integer.parseInt(place.substring(place.indexOf(':') + 1)); }

    /** O PC tem um app mais novo que este? */
    boolean newer(Context c) {
        try { return app > c.getPackageManager().getPackageInfo(c.getPackageName(), 0).getLongVersionCode(); }
        catch (android.content.pm.PackageManager.NameNotFoundException e) { return false; }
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
        if (!id.isEmpty()) c.setRequestProperty("X-Aparelho", id);
        return c;
    }

    private void check(HttpURLConnection c) throws IOException {
        int code = c.getResponseCode();
        if (code != 200) throw new Refused(code);
        app = c.getHeaderFieldInt("X-App", 0);
        if (c.getHeaderField("X-Tipo") != null) kind = c.getHeaderField("X-Tipo");
        String cor = c.getHeaderField("X-Cor");
        if (cor != null && cor.matches("#[0-9a-f]{6}")) color = 0xFF000000 | Integer.parseInt(cor.substring(1), 16);
    }
}
