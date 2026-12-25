package lat.andrigo.landrop;

import android.content.Context;
import android.os.Build;
import android.provider.Settings;

/** Como este aparelho se apresenta ao PC. */
final class Me {
    /** O nome que a pessoa deu ao celular ou, sem ele, o modelo. */
    static String name(Context c) {
        String s = Settings.Global.getString(c.getContentResolver(), Settings.Global.DEVICE_NAME);
        return Finder.clean(s == null || s.trim().isEmpty() ? Build.MANUFACTURER + " " + Build.MODEL : s);
    }

    static String kind(Context c) { return c.getResources().getConfiguration().smallestScreenWidthDp >= 600 ? "tablet" : "celular"; }
}
