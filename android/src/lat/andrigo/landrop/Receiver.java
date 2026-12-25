package lat.andrigo.landrop;

import static lat.andrigo.landrop.Lang.tr;
import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Context;
import android.media.AudioAttributes;
import android.media.AudioManager;
import android.media.MediaPlayer;
import android.net.Uri;
import android.os.Environment;
import android.provider.MediaStore;
import android.webkit.MimeTypeMap;
import java.io.FilterOutputStream;
import java.io.IOException;
import java.io.OutputStream;
import java.util.List;
import java.util.Locale;

/**
 * Recebe o que o PC separou para este aparelho enquanto o app esta aberto, e guarda em Downloads/LanDrop. Nao roda com o
 * app fechado: isso pediria mais permissoes e um servico sempre ligado.
 */
final class Receiver extends Thread {
    static final class Item {
        final String name;
        volatile String state = tr("Recebendo…");
        volatile Uri file;
        Item(String name) { this.name = name; }
    }

    enum State { LOOKING, READY, MISSING, REFUSED }

    /** Chamado fora da thread da tela. */
    interface Listener {
        void state(Receiver from, State state);
        void item(Item item, boolean fresh);
        void working(boolean on);
    }

    /** O celular nao conseguiu gravar. */
    private static final class Disk extends IOException { Disk(Throwable e) { super(e); } }

    final Pc pc;
    private final Context c;
    private final Listener listener;
    private volatile boolean on = true;

    Receiver(Context c, Pc pc, Listener listener) { this.c = c.getApplicationContext(); this.pc = pc; this.listener = listener; }

    /** Para de esperar. O arquivo que estiver no meio do caminho termina. */
    void end() {
        on = false;
        pc.stop();
        interrupt();
    }

    @Override public void run() {
        int pause = 3000;
        listener.state(this, State.LOOKING);
        while (on) {
            try {
                pc.reach(c);
                pc.save(c); // nome e cor podem ter mudado
                if (!on) return;
                listener.state(this, State.READY);
                pause = 3000;
                while (on) {
                    boolean came = false;
                    try { for (String[] p : pc.waiting()) if (on) came |= take(p[0], p[1]); }
                    finally { if (came) chime(); } // um som so, mesmo com varios arquivos
                }
            } catch (Pc.Refused e) {
                if (e.code == 401) { listener.state(this, State.REFUSED); return; }
                if (e.code == 404) return; // PC com versao antiga: so recebe
                pause = rest(pause);
            } catch (IOException e) {
                if (!on) return;
                listener.state(this, State.MISSING);
                pause = rest(pause);
            }
        }
    }

    private int rest(int ms) {
        try { sleep(ms); } catch (InterruptedException ignored) { }
        return Math.min(ms * 2, 30000);
    }

    /** Como som de aviso: segue o volume das notificacoes e fica mudo no silencioso. */
    private void chime() {
        try {
            AudioAttributes how = new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_NOTIFICATION).setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION).build();
            MediaPlayer p = MediaPlayer.create(c, R.raw.chegou, how, AudioManager.AUDIO_SESSION_ID_GENERATE);
            if (p == null) return;
            p.setOnCompletionListener(MediaPlayer::release);
            p.start();
        } catch (RuntimeException ignored) { } // sem som, o arquivo ja chegou
    }

    /** Se o arquivo ficou guardado. */
    private boolean take(String parcel, String given) throws IOException {
        String name = given.replaceAll("[\\\\/:*?\"<>|\\p{Cc}]", "_");
        Item item = new Item(name);
        listener.item(item, true);
        listener.working(true);
        ContentResolver r = c.getContentResolver();
        Uri file = null;
        boolean done = false;
        try {
            ContentValues v = new ContentValues();
            v.put(MediaStore.Downloads.DISPLAY_NAME, name);
            v.put(MediaStore.Downloads.MIME_TYPE, mime(name));
            v.put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/LanDrop");
            v.put(MediaStore.Downloads.IS_PENDING, 1);
            try { file = r.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, v); } catch (RuntimeException e) { throw new Disk(e); }
            if (file == null) throw new Disk(null);
            try (OutputStream raw = r.openOutputStream(file)) {
                if (raw == null) throw new Disk(null);
                pc.fetch(parcel, new Guarded(raw), p -> { item.state = tr("Recebendo {0}", p + "%"); listener.item(item, false); });
            }
            v.clear();
            v.put(MediaStore.Downloads.IS_PENDING, 0);
            r.update(file, v, null, null);
            done = true;
            item.file = file;
            item.state = tr("Em Downloads/LanDrop");
            listener.item(item, false);
            pc.finish(parcel, true);
        } catch (Disk e) {
            fail(item, tr("Não deu para guardar. Veja se há espaço no celular."));
            pc.finish(parcel, false);
        } catch (Pc.Refused e) {
            if (!done) fail(item, e.code == 410 ? tr("O PC cancelou o envio") : tr("O envio foi interrompido"));
            if (e.code != 410) throw e;
        } catch (IOException e) {
            if (!done) fail(item, tr("O envio foi interrompido"));
            throw e;
        } finally {
            if (!done && file != null) r.delete(file, null, null);
            listener.working(false);
        }
        return done;
    }

    private void fail(Item item, String why) { item.state = why; listener.item(item, false); }

    static String mime(String name) {
        int dot = name.lastIndexOf('.');
        String m = dot < 0 ? null : MimeTypeMap.getSingleton().getMimeTypeFromExtension(name.substring(dot + 1).toLowerCase(Locale.ROOT));
        return m == null ? "application/octet-stream" : m;
    }

    /** Separa a falha de gravar da falha da rede. */
    private static final class Guarded extends FilterOutputStream {
        Guarded(OutputStream to) { super(to); }
        @Override public void write(byte[] b, int from, int n) throws IOException { try { out.write(b, from, n); } catch (IOException e) { throw new Disk(e); } }
    }
}
