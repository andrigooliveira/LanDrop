package lat.andrigo.landrop;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.os.Bundle;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.io.IOException;

/** Mostra a qual PC o app esta conectado e recebe o link "Conectar app" da pagina. */
public final class MainActivity extends Activity {
    private TextView title, note;
    private Button forget;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        LinearLayout page = Look.column(this, 24);
        title = Look.text(this, 26, false, true);
        note = Look.text(this, 16, true, false);
        note.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        forget = Look.button(this, "Desconectar", false, () -> { Pc.forget(this); refresh(); });
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.logo);
        page.addView(logo, new LinearLayout.LayoutParams(Look.dp(this, 72), Look.dp(this, 72)));
        page.addView(title, Look.wide(this, 20));
        page.addView(note, Look.wide(this, 8));
        page.addView(forget, Look.wide(this, 28));
        int pad = Look.dp(this, 24);
        page.setOnApplyWindowInsetsListener((v, i) -> {
            v.setPadding(pad + i.getSystemWindowInsetLeft(), pad + i.getSystemWindowInsetTop(), pad + i.getSystemWindowInsetRight(), pad + i.getSystemWindowInsetBottom());
            return i;
        });
        setContentView(page);
        refresh();
        if (state == null) pair(getIntent());
    }

    @Override protected void onNewIntent(Intent i) { super.onNewIntent(i); pair(i); }

    private void refresh() {
        Pc pc = Pc.saved(this);
        Look.shown(forget, pc != null);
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
            catch (Pc.Refused e) { error = "O código mudou. Leia o QR code do PC de novo."; }
            catch (IOException e) { error = "Não achei o PC. Veja se o LanDrop está aberto e se o celular está no mesmo Wi-Fi."; }
            String problem = error;
            runOnUiThread(() -> {
                if (problem == null) { pc.save(this); refresh(); } else note.setText(problem);
            });
        }).start();
    }
}
