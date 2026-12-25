package lat.andrigo.landrop;

import static lat.andrigo.landrop.Lang.tr;
import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.view.Gravity;
import android.view.View;
import android.view.WindowManager;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.io.IOException;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

/** Os PCs conhecidos, a busca por outros e o que chega do PC. Recebe tambem o link "Conectar app" da pagina. */
public final class MainActivity extends Activity implements Receiver.Listener {
    private static final List<Receiver.Item> items = new ArrayList<>(); // os que chegaram desde que o app abriu

    private TextView title, note;
    private LinearLayout arrived, known, around;
    private View arrivedHead, knownHead, aroundHead;
    private Button search, update;
    private Receiver receiver;
    private Receiver.State state = Receiver.State.LOOKING;
    private final Map<Receiver.Item, TextView> lines = new HashMap<>();
    private final List<Finder.Found> found = new ArrayList<>();
    private boolean searching, searched, shown;
    private AlertDialog dialog;
    private Meet meet;

    @Override protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        Lang.start(this);
        LinearLayout page = Look.column(this, 0);
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.logo);
        title = Look.text(this, 27, false, true);
        title.setGravity(Gravity.CENTER);
        note = Look.text(this, 16, true, false);
        note.setGravity(Gravity.CENTER);
        note.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        TextView version = Look.text(this, 16, false, false);
        version.setText(tr("Versão {0}", version()));
        TextView secret = Look.text(this, 16, false, false);
        secret.setText(tr("Envio criptografado"));
        update = Look.pill(this, tr("Atualizar"), true, this::update);
        search = Look.pill(this, tr("Procurar PCs"), true, this::search);
        LinearLayout.LayoutParams at = new LinearLayout.LayoutParams(Look.dp(this, 84), Look.dp(this, 84));
        at.gravity = Gravity.CENTER_HORIZONTAL;
        page.addView(logo, at);
        page.addView(title, Look.wide(this, 12));
        page.addView(note, Look.wide(this, 4));
        arrivedHead = section(page, tr("Do PC"), arrived = Look.group(this));
        knownHead = section(page, tr("PCs conhecidos"), known = Look.group(this));
        aroundHead = section(page, tr("Na sua rede"), around = Look.group(this));
        LinearLayout.LayoutParams wide = Look.wide(this, 16);
        page.addView(search, wide);
        page.addView(Look.group(this, Look.row(this, R.drawable.i_lock, secret, null), Look.row(this, R.drawable.i_restart, version, update)), Look.wide(this, 28));
        ScrollView scroll = new ScrollView(this); // letra grande ou tela deitada
        scroll.setBackground(Look.glow(this));
        scroll.setClipToPadding(false);
        scroll.addView(page);
        // A margem e fixa: antes do Android 15 o aviso abaixo pode nao vir, porque o sistema ja afastou a tela das barras.
        int side = Look.dp(this, 18);
        page.setPadding(side, Look.dp(this, 40), side, side);
        scroll.setOnApplyWindowInsetsListener((v, i) -> {
            v.setPadding(i.getSystemWindowInsetLeft(), i.getSystemWindowInsetTop(), i.getSystemWindowInsetRight(), i.getSystemWindowInsetBottom());
            return i;
        });
        setContentView(scroll);
        Look.shown(update, false);
        if (saved == null) pair(getIntent());
    }

    private View section(LinearLayout page, String name, LinearLayout group) {
        TextView head = Look.text(this, 14, true, true);
        head.setText(name);
        head.setPadding(Look.dp(this, 14), 0, 0, 0);
        head.setAccessibilityHeading(true);
        page.addView(head, Look.wide(this, 24));
        page.addView(group, Look.wide(this, 7));
        return head;
    }

    @Override protected void onNewIntent(Intent i) { super.onNewIntent(i); pair(i); }

    @Override protected void onStart() {
        super.onStart();
        shown = true;
        draw();
        listen();
        if (Pc.saved(this) == null && getIntent().getData() == null) search();
    }

    @Override protected void onStop() {
        shown = false;
        if (receiver != null) receiver.end();
        receiver = null;
        super.onStop();
    }

    @Override protected void onDestroy() {
        drop();
        super.onDestroy();
    }

    /** Fala com o PC em uso: ve se ele atende, se tem versao nova do app e se ha algo para receber. */
    private void listen() {
        if (receiver != null) receiver.end();
        receiver = null;
        state = Receiver.State.LOOKING;
        Look.shown(update, false);
        Pc pc = Pc.saved(this);
        if (pc != null && shown) (receiver = new Receiver(this, pc, this)).start();
        draw();
    }

    // ---- Do Receiver ----

    @Override public void state(Receiver from, Receiver.State now) {
        ui(() -> {
            if (from != receiver) return;
            state = now;
            if (now == Receiver.State.READY) Look.shown(update, from.pc.newer(this));
            draw();
        });
    }

    @Override public void item(Receiver.Item item, boolean fresh) {
        ui(() -> {
            if (fresh) items.add(0, item);
            TextView line = lines.get(item);
            if (fresh || line == null || item.file != null) draw(); else line.setText(item.state);
        });
    }

    @Override public void working(boolean on) {
        ui(() -> { if (on) getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON); else getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON); });
    }

    // ---- Tela ----

    private void draw() {
        List<Pc> all = Pc.all(this);
        Pc now = Pc.saved(this);
        title.setText(now == null ? tr("Conecte ao PC") : now.name);
        note.setText(now == null ? tr("Abra o LanDrop no PC. Os dois precisam estar no mesmo Wi-Fi.")
            : state == Receiver.State.READY ? tr("Conectado. Para enviar, toque em Compartilhar em qualquer app e escolha LanDrop. Deixe esta tela aberta para receber do PC.")
            : state == Receiver.State.MISSING ? tr("Não achei o PC agora. Veja se o LanDrop está aberto e se o celular está no mesmo Wi-Fi.")
            : state == Receiver.State.REFUSED ? tr("Este PC não reconhece mais o celular. Toque em Procurar PCs para conectar de novo.") : tr("Procurando o PC…"));

        List<View> rows = new ArrayList<>();
        lines.clear();
        for (Receiver.Item i : items.subList(0, Math.min(items.size(), 20))) {
            TextView line = Look.text(this, 14, true, false);
            line.setText(i.state);
            lines.put(i, line);
            rows.add(Look.row(this, R.drawable.i_folder, Look.two(this, i.name, line), i.file == null ? null : named(Look.pill(this, tr("Abrir"), false, () -> open(i)), tr("Abrir {0}", i.name))));
        }
        fill(arrivedHead, arrived, rows);

        rows = new ArrayList<>();
        for (Pc p : all) {
            boolean mine = now != null && p.key.equals(now.key);
            TextView line = Look.text(this, 14, true, false);
            line.setText(!mine ? tr("Toque para usar este") : state == Receiver.State.READY ? tr("Conectado") : state == Receiver.State.LOOKING ? tr("Procurando…") : state == Receiver.State.REFUSED ? tr("Desconectado pelo PC") : tr("Fora de alcance"));
            if (mine && state == Receiver.State.READY) line.setTextColor(getColor(R.color.bom));
            LinearLayout row = Look.row(this, icon(p.kind), Look.two(this, p.name, line), named(Look.pill(this, tr("Esquecer"), false, () -> forget(p)), tr("Esquecer {0}", p.name)));
            if (!mine) row.setOnClickListener(v -> { p.use(this); listen(); });
            rows.add(row);
        }
        fill(knownHead, known, rows);

        rows = new ArrayList<>();
        synchronized (found) {
            for (Finder.Found f : found) {
                boolean old = false;
                for (Pc p : all) old |= p.print.equals(f.print);
                TextView line = Look.text(this, 14, true, false);
                line.setText(old ? tr("Já é conhecido") : f.kind.equals("notebook") ? tr("Notebook") : tr("PC de mesa"));
                rows.add(Look.row(this, icon(f.kind), Look.two(this, f.name, line), named(Look.pill(this, old ? tr("Reconectar") : tr("Conectar"), !old, () -> meet(f)), tr("Conectar a {0}", f.name))));
            }
        }
        if (searching && rows.isEmpty()) {
            TextView sent = Look.text(this, 16, true, false);
            sent.setText(tr("Procurando…"));
            rows.add(Look.row(this, R.drawable.i_desktop, sent, null));
        } else if (!searching && searched && rows.isEmpty()) {
            TextView sent = Look.text(this, 15, true, false);
            sent.setText(tr("Nenhum PC encontrado. Veja se o LanDrop está aberto e atualizado no PC e se os dois estão no mesmo Wi-Fi. Você também pode ler o QR code do PC com a câmera."));
            rows.add(Look.row(this, R.drawable.i_desktop, sent, null));
        }
        fill(aroundHead, around, rows);
        search.setText(searching ? tr("Procurando…") : searched ? tr("Procurar de novo") : tr("Procurar PCs"));
        search.setEnabled(!searching);
        search.setAlpha(searching ? 0.55f : 1);
    }

    private void fill(View head, LinearLayout group, List<View> rows) {
        Look.shown(head, !rows.isEmpty());
        Look.shown(group, !rows.isEmpty());
        Look.fill(this, group, rows.toArray(new View[0]));
    }

    private static Button named(Button b, String name) { b.setContentDescription(name); return b; }

    private static int icon(String kind) { return "notebook".equals(kind) ? R.drawable.i_laptop : R.drawable.i_desktop; }

    private void open(Receiver.Item i) {
        try { startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(i.file, Receiver.mime(i.name)).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)); }
        catch (ActivityNotFoundException | SecurityException e) { note.setText(tr("Nenhum app abre esse arquivo. Ele está em Downloads/LanDrop.")); }
    }

    private void forget(Pc p) {
        new AlertDialog.Builder(this).setTitle(tr("Esquecer {0}?", p.name)).setMessage(tr("Para enviar para ele de novo, será preciso conectar outra vez."))
            .setNegativeButton(tr("Cancelar"), null)
            .setPositiveButton(tr("Esquecer"), (d, w) -> { p.forget(this); listen(); }).show();
    }

    // ---- Busca ----

    private void search() {
        if (searching) return;
        searching = true;
        synchronized (found) { found.clear(); }
        draw();
        new Thread(() -> {
            try {
                Finder.search(Finder.PORT, f -> {
                    if (f.name == null || !Pc.local(f.place.substring(0, f.place.indexOf(':')))) return false;
                    synchronized (found) {
                        for (Finder.Found o : found) if (o.print.equals(f.print)) return false; // o mesmo PC em outra placa de rede
                        found.add(f);
                    }
                    ui(this::draw);
                    return false;
                });
            } catch (IOException ignored) { } // sem rede: a lista fica vazia
            ui(() -> { searching = false; searched = true; draw(); });
        }).start();
    }

    /** Conecta sem QR code: o mesmo numero tem de aparecer nas duas telas. */
    private void meet(Finder.Found f) {
        drop();
        LinearLayout box = Look.column(this, 0);
        int side = Look.dp(this, 24);
        box.setPadding(side, Look.dp(this, 14), side, 0);
        TextView code = Look.text(this, 38, false, true), words = Look.text(this, 16, true, false);
        code.setGravity(Gravity.CENTER);
        code.setTag("numero");
        code.setLetterSpacing(0.06f);
        words.setText(tr("Falando com o PC…"));
        words.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        box.addView(code, Look.wide(this, 0));
        box.addView(words, Look.wide(this, 8));
        Look.shown(code, false);
        AlertDialog d = dialog = new AlertDialog.Builder(this).setTitle(tr("Conectar a {0}", f.name)).setView(box).setCancelable(false)
            .setNegativeButton(tr("Cancelar"), (x, w) -> drop()).setPositiveButton(tr("É o mesmo"), null).create();
        d.show();
        Button yes = d.getButton(AlertDialog.BUTTON_POSITIVE);
        Look.shown(yes, false);
        String host = f.place.substring(0, f.place.indexOf(':'));
        new Thread(() -> {
            try {
                Meet m = new Meet(host, f.secure, Me.kind(this), Me.name(this));
                ui(() -> {
                    if (dialog != d) { new Thread(m::leave).start(); return; }
                    meet = m;
                    code.setText(m.code.substring(0, 3) + " " + m.code.substring(3));
                    words.setText(tr("O PC está mostrando este mesmo número? Se for diferente ou se nada apareceu lá, cancele."));
                    Look.shown(code, true);
                    Look.shown(yes, true);
                    yes.setOnClickListener(v -> {
                        Look.shown(yes, false);
                        words.setText(tr("Agora clique em Conectar no PC."));
                        new Thread(() -> join(d, words, f, m)).start();
                    });
                });
            } catch (Meet.No e) { fail(d, words, e.code == 409 ? tr("O PC está atendendo outro pedido ou acabou de recusar um. Espere uns segundos e tente de novo.") : tr("O PC não aceitou o pedido.")); }
            catch (IOException e) { fail(d, words, tr("O PC não respondeu. Tente de novo.")); }
        }).start();
    }

    private void join(AlertDialog d, TextView words, Finder.Found f, Meet m) {
        try {
            String[] got = m.join();
            Pc pc = Pc.met(f, got[0], got[1]);
            pc.hello(); // ja pela chave nova: confere que e o mesmo PC
            if (!pc.print.equals(Wire.hex(java.util.Arrays.copyOf(m.print(), 8)))) throw new IOException("outro PC");
            pc.add(this);
            ui(() -> {
                if (dialog == d) { dialog = null; meet = null; d.dismiss(); }
                synchronized (found) { found.clear(); }
                searched = false;
                listen();
            });
        } catch (Meet.No e) { fail(d, words, tr("O PC recusou ou o tempo acabou.")); }
        catch (IOException e) { fail(d, words, tr("A conexão caiu. Tente de novo.")); }
    }

    private void fail(AlertDialog d, TextView words, String why) { ui(() -> { if (dialog == d) { meet = null; ((View) words.getParent()).findViewWithTag("numero").setVisibility(View.GONE); words.setText(why); } }); }

    private void drop() {
        Meet m = meet;
        AlertDialog d = dialog;
        meet = null;
        dialog = null;
        if (d != null) d.dismiss();
        if (m != null) new Thread(m::leave).start();
    }

    // ---- QR code e versao ----

    /** O navegador baixa o app novo do PC e o Android instala: assim o LanDrop nao precisa de permissao para instalar nada. */
    private void update() {
        Pc pc = Pc.saved(this);
        if (pc == null) return;
        try { startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("http://" + pc.place + "/landrop.apk?v=" + pc.app))); }
        catch (ActivityNotFoundException e) { note.setText(tr("Não achei um navegador para baixar a versão nova.")); }
    }

    private String version() {
        try { return getPackageManager().getPackageInfo(getPackageName(), 0).versionName; }
        catch (android.content.pm.PackageManager.NameNotFoundException e) { return ""; }
    }

    private void pair(Intent i) {
        if (!Intent.ACTION_VIEW.equals(i.getAction())) return;
        Pc pc = Pc.from(i.getData());
        if (pc == null) { note.setText(tr("Esse link não é válido. Leia o QR code do PC de novo.")); return; }
        // Um site qualquer pode abrir este link, entao a pessoa sempre confirma.
        new AlertDialog.Builder(this)
            .setTitle(tr("Conectar a este PC?"))
            .setMessage(pc.place + "\n\n" + tr("Tudo o que você compartilhar com o LanDrop vai para ele. O endereço deve ser o mesmo que aparece embaixo do QR code."))
            .setNegativeButton(tr("Cancelar"), null)
            .setPositiveButton(tr("Conectar"), (d, w) -> connect(pc))
            .show();
    }

    private void connect(Pc pc) {
        note.setText(tr("Conectando…"));
        new Thread(() -> {
            String error = null;
            try { pc.hello(); pc.add(this); }
            catch (Pc.Refused | Wire.Stranger e) { error = tr("O código mudou. Leia o QR code do PC de novo."); }
            catch (IOException e) { error = tr("Não achei o PC. Veja se o LanDrop está aberto e se o celular está no mesmo Wi-Fi."); }
            String problem = error;
            ui(() -> { if (problem == null) listen(); else note.setText(problem); });
        }).start();
    }

    private void ui(Runnable r) { runOnUiThread(() -> { if (!isDestroyed()) r.run(); }); }
}
