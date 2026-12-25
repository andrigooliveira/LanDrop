package lat.andrigo.landrop;

import static lat.andrigo.landrop.Lang.tr;
import android.app.Activity;
import android.content.ContentResolver;
import android.content.Intent;
import android.content.res.AssetFileDescriptor;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.os.Parcelable;
import android.provider.OpenableColumns;
import android.view.Gravity;
import android.view.WindowManager;
import android.webkit.MimeTypeMap;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.TextView;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.ArrayList;
import java.util.List;

/** A folha que sobe ao escolher LanDrop em Compartilhar: envia, mostra o progresso e sai. */
public final class ShareActivity extends Activity {
    private final List<Uri> files = new ArrayList<>();
    private String text;
    private Pc pc;
    private int next; // o primeiro que ainda nao chegou, para tentar de novo dali
    private TextView title, note;
    private ProgressBar bar;
    private Button again, close;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        Lang.start(this);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        build();
        read(getIntent());
        pc = Pc.saved(this);
        if (pc == null) stop(tr("Conecte ao PC primeiro"), tr("Abra o app LanDrop e toque em Procurar PCs."), false);
        else if (files.isEmpty() && text == null) stop(tr("Nada para enviar"), tr("Esse app não compartilhou um arquivo ou texto."), false);
        else start();
    }

    @Override protected void onDestroy() {
        if (pc != null) pc.stop();
        super.onDestroy();
    }

    private void build() {
        LinearLayout sheet = Look.column(this, 18);
        sheet.setBackground(Look.panel(this, R.color.folha, 22));
        title = Look.text(this, 18, false, true);
        note = Look.text(this, 15, true, false);
        note.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        LinearLayout words = Look.column(this, 0);
        words.addView(title);
        words.addView(note, Look.wide(this, 2));
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.logo);
        LinearLayout head = new LinearLayout(this);
        head.setGravity(Gravity.CENTER_VERTICAL);
        head.addView(logo, new LinearLayout.LayoutParams(Look.dp(this, 48), Look.dp(this, 48)));
        LinearLayout.LayoutParams beside = new LinearLayout.LayoutParams(0, -2, 1);
        beside.setMarginStart(Look.dp(this, 14));
        head.addView(words, beside);
        bar = Look.bar(this);
        LinearLayout.LayoutParams thin = new LinearLayout.LayoutParams(-1, Look.dp(this, 4));
        thin.topMargin = Look.dp(this, 16);
        again = Look.pill(this, tr("Tentar de novo"), true, this::start);
        close = Look.pill(this, tr("Cancelar"), false, this::finish);
        LinearLayout buttons = new LinearLayout(this);
        buttons.setGravity(Gravity.END);
        buttons.addView(close);
        LinearLayout.LayoutParams next = new LinearLayout.LayoutParams(-2, -2);
        next.setMarginStart(Look.dp(this, 10));
        buttons.addView(again, next);
        sheet.addView(head);
        sheet.addView(bar, thin);
        sheet.addView(buttons, Look.wide(this, 16));
        FrameLayout root = new FrameLayout(this);
        FrameLayout.LayoutParams at = new FrameLayout.LayoutParams(-1, -2, Gravity.BOTTOM);
        int m = Look.dp(this, 12);
        at.setMargins(m, m, m, m);
        root.addView(sheet, at);
        root.setOnApplyWindowInsetsListener((v, i) -> {
            v.setPadding(i.getSystemWindowInsetLeft(), i.getSystemWindowInsetTop(), i.getSystemWindowInsetRight(), i.getSystemWindowInsetBottom());
            return i;
        });
        setContentView(root);
    }

    private void read(Intent i) {
        if (Intent.ACTION_SEND_MULTIPLE.equals(i.getAction())) {
            ArrayList<Parcelable> all = i.getParcelableArrayListExtra(Intent.EXTRA_STREAM);
            if (all != null) for (Parcelable p : all) add(p);
        } else add(i.getParcelableExtra(Intent.EXTRA_STREAM));
        CharSequence t = i.getCharSequenceExtra(Intent.EXTRA_TEXT);
        if (files.isEmpty() && t != null && t.toString().trim().length() > 0) text = t.toString().trim();
    }

    /** So content://: um file:// poderia apontar para os dados do proprio LanDrop. */
    private void add(Parcelable p) {
        if (p instanceof Uri && ContentResolver.SCHEME_CONTENT.equals(((Uri) p).getScheme())) files.add((Uri) p);
    }

    private void start() {
        title.setText(tr("Enviando para {0}", pc.name));
        note.setText("");
        bar.setProgress(0);
        Look.shown(bar, true);
        Look.shown(again, false);
        close.setText(tr("Cancelar"));
        new Thread(this::work).start();
    }

    private void work() {
        try {
            pc.reach(this);
            if (text != null) pc.text(text);
            for (; next < files.size(); next++) send(files.get(next), next);
            pc.save(this); // a cor pode ter mudado no PC
            boolean tell = pc.newer(this) && Pc.tellOnce(this, pc.app);
            ui(() -> {
                title.setText(text != null ? tr("Copiado no PC") : files.size() == 1 ? tr("Chegou no PC") : tr("{0} arquivos no PC", files.size()));
                Look.shown(bar, false);
                Look.shown(note, tell);
                if (tell) note.setText(tr("Há uma versão nova do app. Abra o LanDrop para atualizar."));
                close.setText(tr("Fechar"));
                close.postDelayed(this::finish, tell ? 4000 : 1300);
            });
        } catch (Pc.Refused e) {
            ui(() -> {
                if (e.code == 401) stop(tr("O PC não reconhece mais este celular"), tr("Abra o app LanDrop e conecte de novo."), false);
                else if (e.code == 507) stop(tr("O PC está sem espaço"), tr("Libere espaço no PC e tente de novo."), true);
                else if (e.code == 413) stop(tr("Grande demais"), tr("O limite é de 20 GB por arquivo."), false);
                else stop(tr("Não deu certo"), tr("O PC não conseguiu guardar o arquivo."), true);
            });
        } catch (SecurityException | java.io.FileNotFoundException e) {
            ui(() -> stop(tr("Não consegui abrir o arquivo"), tr("O app de origem não liberou o acesso. Compartilhe de novo."), false));
        } catch (IOException e) {
            ui(() -> stop(tr("Não achei o PC"), tr("Veja se o LanDrop está aberto e se o celular está no mesmo Wi-Fi."), true));
        }
    }

    private void send(Uri uri, int index) throws IOException {
        String name = name(uri);
        String shown = files.size() == 1 ? name : tr("{0} de {1}", index + 1, files.size()) + " · " + name;
        ui(() -> { note.setText(shown); bar.setProgress(0); });
        long size = -1;
        try (AssetFileDescriptor f = getContentResolver().openAssetFileDescriptor(uri, "r")) { if (f != null) size = f.getLength(); }
        File copy = null;
        try {
            if (size < 0) { // sem tamanho conhecido (arquivo na nuvem, por exemplo): guarda uma copia para medir
                copy = File.createTempFile("envio", null, getCacheDir());
                try (InputStream in = open(uri); FileOutputStream out = new FileOutputStream(copy)) { android.os.FileUtils.copy(in, out); }
                size = copy.length();
            }
            try (InputStream in = copy != null ? new FileInputStream(copy) : open(uri)) {
                pc.file(name, in, size, p -> ui(() -> bar.setProgress(p)));
            }
        } finally { if (copy != null) copy.delete(); }
    }

    private InputStream open(Uri uri) throws IOException {
        InputStream in = getContentResolver().openInputStream(uri);
        if (in == null) throw new java.io.FileNotFoundException();
        return in;
    }

    private String name(Uri uri) {
        String name = null;
        try (Cursor c = getContentResolver().query(uri, new String[] { OpenableColumns.DISPLAY_NAME }, null, null, null)) {
            if (c != null && c.moveToFirst()) name = c.getString(0);
        } catch (RuntimeException ignored) { } // ha apps que nao respondem a consulta
        if (name == null || name.isEmpty()) name = tr("arquivo");
        if (name.indexOf('.') < 0) {
            String ext = MimeTypeMap.getSingleton().getExtensionFromMimeType(getContentResolver().getType(uri));
            if (ext != null) name += "." + ext;
        }
        return name;
    }

    private void stop(String what, String why, boolean retry) {
        title.setText(what);
        note.setText(why);
        Look.shown(bar, false);
        Look.shown(again, retry);
        close.setText(tr("Fechar"));
    }

    private void ui(Runnable r) { runOnUiThread(() -> { if (!isDestroyed()) r.run(); }); }
}
