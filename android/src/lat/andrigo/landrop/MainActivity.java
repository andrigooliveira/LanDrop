package lat.andrigo.landrop;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.os.Bundle;
import android.view.Gravity;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.io.IOException;

/** Mostra a qual PC o app esta conectado e recebe o link "Conectar app" da pagina. */
public final class MainActivity extends Activity {
    private TextView title, note, place;
    private LinearLayout group;
    private Button update;
    private boolean asked; // foi as configuracoes liberar a instalacao
    private volatile boolean checking;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        LinearLayout page = Look.column(this, 0);
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.logo);
        title = Look.text(this, 27, false, true);
        title.setGravity(Gravity.CENTER);
        note = Look.text(this, 16, true, false);
        note.setGravity(Gravity.CENTER);
        note.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        place = Look.text(this, 16, false, false);
        TextView version = Look.text(this, 16, false, false);
        version.setText("Versão " + version());
        TextView secret = Look.text(this, 16, false, false);
        secret.setText("Envio criptografado");
        update = Look.pill(this, "Atualizar", true, this::update);
        Button forget = Look.pill(this, "Desconectar", false, () -> { Pc.forget(this); Look.shown(update, false); refresh(); });
        group = Look.group(this, Look.row(this, R.drawable.i_desktop, place, forget), Look.row(this, R.drawable.i_lock, secret, null), Look.row(this, R.drawable.i_restart, version, update));
        LinearLayout.LayoutParams at = new LinearLayout.LayoutParams(Look.dp(this, 92), Look.dp(this, 92));
        at.gravity = Gravity.CENTER_HORIZONTAL;
        page.addView(logo, at);
        page.addView(title, Look.wide(this, 14));
        page.addView(note, Look.wide(this, 4));
        page.addView(group, Look.wide(this, 28));
        ScrollView scroll = new ScrollView(this); // letra grande ou tela deitada
        scroll.setBackground(Look.glow(this));
        scroll.setClipToPadding(false);
        scroll.addView(page);
        int side = Look.dp(this, 18), top = Look.dp(this, 48);
        scroll.setOnApplyWindowInsetsListener((v, i) -> {
            v.setPadding(side + i.getSystemWindowInsetLeft(), top + i.getSystemWindowInsetTop(), side + i.getSystemWindowInsetRight(), side + i.getSystemWindowInsetBottom());
            return i;
        });
        setContentView(scroll);
        Look.shown(update, false);
        refresh();
        if (state == null) pair(getIntent());
    }

    @Override protected void onNewIntent(Intent i) { super.onNewIntent(i); pair(i); }

    @Override protected void onResume() {
        super.onResume();
        if (asked) { asked = false; if (AppUpdate.allowed(this)) { update(); return; } }
        look();
    }

    /** Ve se o PC responde e se ele tem uma versao nova do app. */
    private void look() {
        Pc pc = Pc.saved(this);
        if (pc == null || checking) return;
        checking = true;
        new Thread(() -> {
            try {
                pc.reach(this);
                runOnUiThread(() -> { refresh(); Look.shown(update, AppUpdate.ready(this, pc)); });
                if (AppUpdate.ready(this, pc) && AppUpdate.silent(this)) AppUpdate.run(getApplicationContext(), pc);
            } catch (Pc.Refused e) { say("O código mudou. Leia o QR code do PC de novo."); }
            catch (IOException e) { say("Não achei o PC agora. Veja se o LanDrop está aberto e se o celular está no mesmo Wi-Fi."); }
            finally { checking = false; }
        }).start();
    }

    private void say(String text) { runOnUiThread(() -> note.setText(text)); }

    private void update() {
        Pc pc = Pc.saved(this);
        if (pc == null) return;
        if (!AppUpdate.allowed(this)) {
            asked = true;
            android.widget.Toast.makeText(this, "Permita que o LanDrop instale apps e volte", android.widget.Toast.LENGTH_LONG).show();
            startActivity(new Intent(android.provider.Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, android.net.Uri.parse("package:" + getPackageName())));
            return;
        }
        new Thread(() -> {
            try { pc.reach(this); AppUpdate.run(getApplicationContext(), pc); }
            catch (IOException e) { say("Não deu para atualizar o app. Tente de novo."); }
        }).start();
    }

    private String version() {
        try { return getPackageManager().getPackageInfo(getPackageName(), 0).versionName; }
        catch (android.content.pm.PackageManager.NameNotFoundException e) { return ""; }
    }

    private void refresh() {
        Pc pc = Pc.saved(this);
        Look.shown(group, pc != null);
        if (pc != null) place.setText(pc.place.substring(0, pc.place.indexOf(':')));
        title.setText(pc == null ? "Conecte ao PC" : pc.name);
        note.setText(pc == null
            ? "No PC, clique no ícone do LanDrop, perto do relógio. Leia o QR code com a câmera e, na página que abrir, toque em Conectar app."
            : "Conectado. Em qualquer app, toque em Compartilhar e escolha LanDrop.");
    }

    private void pair(Intent i) {
        if (!Intent.ACTION_VIEW.equals(i.getAction())) return;
        Pc pc = Pc.from(i.getData());
        if (pc == null) { note.setText("Esse link não é válido. Leia o QR code do PC de novo."); return; }
        // Um site qualquer pode abrir este link, entao a pessoa sempre confirma.
        new AlertDialog.Builder(this)
            .setTitle("Conectar a este PC?")
            .setMessage(pc.place + "\n\nTudo o que você compartilhar com o LanDrop vai para ele. O endereço deve ser o mesmo que aparece embaixo do QR code.")
            .setNegativeButton("Cancelar", null)
            .setPositiveButton("Conectar", (d, w) -> connect(pc))
            .show();
    }

    private void connect(Pc pc) {
        note.setText("Conectando…");
        new Thread(() -> {
            String error = null;
            try { pc.hello(); }
            catch (Pc.Refused | Wire.Stranger e) { error = "O código mudou. Leia o QR code do PC de novo."; }
            catch (IOException e) { error = "Não achei o PC. Veja se o LanDrop está aberto e se o celular está no mesmo Wi-Fi."; }
            String problem = error;
            runOnUiThread(() -> {
                if (problem == null) { pc.save(this); refresh(); Look.shown(update, AppUpdate.ready(this, pc)); } else note.setText(problem);
            });
        }).start();
    }
}
