package lat.andrigo.landrop;

import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageInstaller;
import android.content.pm.PackageManager;
import android.os.Build;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

/**
 * Pega no PC a versao nova do app. Quem garante que ela e legitima e o Android: ele so troca um app por outro assinado
 * com a mesma chave. Da primeira vez ele pede confirmacao; depois, do Android 12 em diante, instala sozinho.
 */
public final class AppUpdate extends BroadcastReceiver {
    static boolean ready(Context c, Pc pc) { return pc != null && pc.app > own(c); }

    static long own(Context c) {
        try { return c.getPackageManager().getPackageInfo(c.getPackageName(), 0).getLongVersionCode(); }
        catch (PackageManager.NameNotFoundException e) { return Long.MAX_VALUE; }
    }

    static boolean allowed(Context c) { return c.getPackageManager().canRequestPackageInstalls(); }

    /** O Android dispensa a pergunta quando foi o proprio app que instalou a versao atual. */
    static boolean silent(Context c) {
        if (Build.VERSION.SDK_INT < 31 || !allowed(c)) return false;
        try { return c.getPackageName().equals(c.getPackageManager().getInstallSourceInfo(c.getPackageName()).getInstallingPackageName()); }
        catch (PackageManager.NameNotFoundException e) { return false; }
    }

    /** Baixa e entrega ao Android. Fora da thread da tela. */
    static void run(Context c, Pc pc) throws IOException {
        File apk = new File(c.getCacheDir(), "novo.apk");
        try {
            pc.app(apk);
            PackageInfo info = c.getPackageManager().getPackageArchiveInfo(apk.getPath(), 0);
            if (info == null || !c.getPackageName().equals(info.packageName) || info.getLongVersionCode() <= own(c)) throw new IOException("O PC não tem uma versão mais nova.");
            PackageInstaller installer = c.getPackageManager().getPackageInstaller();
            PackageInstaller.SessionParams how = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
            how.setAppPackageName(c.getPackageName());
            if (Build.VERSION.SDK_INT >= 31) how.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED);
            int id = installer.createSession(how);
            try (PackageInstaller.Session s = installer.openSession(id)) {
                try (InputStream in = new FileInputStream(apk); OutputStream out = s.openWrite("app", 0, apk.length())) {
                    android.os.FileUtils.copy(in, out);
                    s.fsync(out);
                }
                Intent back = new Intent(c, AppUpdate.class);
                int flags = PendingIntent.FLAG_UPDATE_CURRENT | (Build.VERSION.SDK_INT >= 31 ? PendingIntent.FLAG_MUTABLE : 0); // o Android escreve a resposta nele
                s.commit(PendingIntent.getBroadcast(c, id, back, flags).getIntentSender());
            }
        } finally { apk.delete(); }
    }

    /** A resposta do Android. */
    @Override public void onReceive(Context c, Intent i) {
        int status = i.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
        if (status == PackageInstaller.STATUS_PENDING_USER_ACTION) {
            Intent ask = i.getParcelableExtra(Intent.EXTRA_INTENT);
            if (ask != null) c.startActivity(ask.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
        } else if (status != PackageInstaller.STATUS_SUCCESS && status != PackageInstaller.STATUS_FAILURE_ABORTED)
            android.widget.Toast.makeText(c, "O Android não deixou atualizar o LanDrop", android.widget.Toast.LENGTH_LONG).show();
    }
}
