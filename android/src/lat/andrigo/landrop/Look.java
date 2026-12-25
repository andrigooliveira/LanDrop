package lat.andrigo.landrop;

import android.app.Activity;
import android.content.res.ColorStateList;
import android.graphics.Typeface;
import android.graphics.drawable.ClipDrawable;
import android.graphics.drawable.Drawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.LayerDrawable;
import android.graphics.drawable.RippleDrawable;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.TextView;

/** As pecas das duas telas, iguais as dos Ajustes no PC: grupo, linha com icone e botao em capsula. */
final class Look {
    static int dp(Activity a, float v) { return Math.round(v * a.getResources().getDisplayMetrics().density); }

    static TextView text(Activity a, float size, boolean dim, boolean bold) {
        TextView t = new TextView(a);
        t.setTextSize(size);
        t.setTextColor(a.getColor(dim ? R.color.fraco : R.color.texto));
        if (bold) t.setTypeface(Typeface.create("sans-serif-medium", Typeface.BOLD));
        return t;
    }

    static Button pill(Activity a, String label, boolean main, Runnable click) {
        Button b = new Button(a);
        b.setText(label);
        b.setAllCaps(false);
        b.setTextSize(15);
        b.setTextColor(main ? 0xFFFFFFFF : a.getColor(R.color.texto));
        b.setStateListAnimator(null);
        b.setMinWidth(0);
        b.setMinimumWidth(0);
        b.setMinHeight(dp(a, 40));
        b.setMinimumHeight(dp(a, 40));
        b.setPadding(dp(a, 18), 0, dp(a, 18), 0);
        b.setBackground(new RippleDrawable(ColorStateList.valueOf(0x33888888), round(a, main ? Pc.color(a) : a.getColor(R.color.botao), 99), null));
        b.setOnClickListener(v -> click.run());
        return b;
    }

    static GradientDrawable round(Activity a, int color, float corner) {
        GradientDrawable d = new GradientDrawable();
        d.setColor(color);
        d.setCornerRadius(dp(a, corner));
        return d;
    }

    /** Fundo com o contorno fino dos cartoes. */
    static GradientDrawable panel(Activity a, int color, float corner) {
        GradientDrawable d = round(a, a.getColor(color), corner);
        d.setStroke(Math.max(1, dp(a, 1)), a.getColor(R.color.borda));
        return d;
    }

    /** O brilho azul atras do logo, como no instalador. */
    static Drawable glow(Activity a) {
        GradientDrawable d = new GradientDrawable();
        d.setGradientType(GradientDrawable.RADIAL_GRADIENT);
        d.setGradientCenter(0.5f, 0.14f);
        d.setGradientRadius(dp(a, 300));
        d.setColors(new int[] { a.getColor(R.color.brilho), 0x003FB2FF });
        return new LayerDrawable(new Drawable[] { new android.graphics.drawable.ColorDrawable(a.getColor(R.color.fundo)), d });
    }

    static LinearLayout group(Activity a, View... rows) {
        LinearLayout g = column(a, 0);
        g.setPadding(dp(a, 14), 0, dp(a, 14), 0);
        g.setBackground(panel(a, R.color.painel, 16));
        fill(a, g, rows);
        return g;
    }

    /** Troca as linhas do grupo. */
    static void fill(Activity a, LinearLayout g, View... rows) {
        g.removeAllViews();
        for (int i = 0; i < rows.length; i++) {
            if (i > 0) {
                View line = new View(a);
                line.setBackgroundColor(a.getColor(R.color.linha));
                LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(-1, Math.max(1, dp(a, 1)));
                p.setMarginStart(dp(a, 42));
                g.addView(line, p);
            }
            g.addView(rows[i]);
        }
    }

    /** Nome em cima, detalhe embaixo. */
    static LinearLayout two(Activity a, String name, TextView detail) {
        LinearLayout l = column(a, 0);
        TextView t = text(a, 16, false, false);
        t.setText(name);
        t.setMaxLines(2);
        t.setEllipsize(android.text.TextUtils.TruncateAt.END);
        l.addView(t);
        l.addView(detail);
        return l;
    }

    /** end: o botao da direita, ou null. */
    static LinearLayout row(Activity a, int icon, View label, View end) {
        LinearLayout r = new LinearLayout(a);
        r.setGravity(Gravity.CENTER_VERTICAL);
        r.setMinimumHeight(dp(a, 62));
        r.setPadding(0, dp(a, 8), 0, dp(a, 8));
        ImageView i = new ImageView(a);
        i.setImageResource(icon);
        r.addView(i, new LinearLayout.LayoutParams(dp(a, 28), dp(a, 28)));
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(0, -2, 1);
        p.setMarginStart(dp(a, 14));
        r.addView(label, p);
        if (end != null) {
            LinearLayout.LayoutParams q = new LinearLayout.LayoutParams(-2, -2);
            q.setMarginStart(dp(a, 12));
            r.addView(end, q);
        }
        return r;
    }

    static ProgressBar bar(Activity a) {
        ProgressBar b = new ProgressBar(a, null, android.R.attr.progressBarStyleHorizontal);
        LayerDrawable d = new LayerDrawable(new Drawable[] { round(a, a.getColor(R.color.linha), 2), new ClipDrawable(round(a, Pc.color(a), 2), Gravity.START, ClipDrawable.HORIZONTAL) });
        d.setId(0, android.R.id.background);
        d.setId(1, android.R.id.progress);
        b.setProgressDrawable(d);
        return b;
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
