package lat.andrigo.landrop;

import android.app.Activity;
import android.content.res.ColorStateList;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;

/** As pecas das duas telas. */
final class Look {
    static int dp(Activity a, float v) { return Math.round(v * a.getResources().getDisplayMetrics().density); }

    static TextView text(Activity a, float size, boolean dim, boolean bold) {
        TextView t = new TextView(a);
        t.setTextSize(size);
        t.setTextColor(a.getColor(dim ? R.color.fraco : R.color.texto));
        if (bold) t.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        return t;
    }

    static Button button(Activity a, String label, boolean main, Runnable click) {
        Button b = new Button(a);
        b.setText(label);
        b.setAllCaps(false);
        b.setTextSize(16);
        b.setTextColor(main ? 0xFFFFFFFF : a.getColor(R.color.texto));
        b.setStateListAnimator(null);
        b.setMinHeight(dp(a, 52));
        b.setBackground(new RippleDrawable(ColorStateList.valueOf(0x33888888), round(a, main ? Pc.color(a) : a.getColor(R.color.botao), 16), null));
        b.setOnClickListener(v -> click.run());
        return b;
    }

    static GradientDrawable round(Activity a, int color, float corner) {
        GradientDrawable d = new GradientDrawable();
        d.setColor(color);
        d.setCornerRadius(dp(a, corner));
        return d;
    }

    static LinearLayout.LayoutParams wide(Activity a, int top) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(-1, -2);
        p.topMargin = dp(a, top);
        return p;
    }

    static LinearLayout column(Activity a, int padding) {
        LinearLayout l = new LinearLayout(a);
        l.setOrientation(LinearLayout.VERTICAL);
        l.setGravity(Gravity.START);
        l.setPadding(dp(a, padding), dp(a, padding), dp(a, padding), dp(a, padding));
        return l;
    }

    static void shown(View v, boolean on) { v.setVisibility(on ? View.VISIBLE : View.GONE); }
}
