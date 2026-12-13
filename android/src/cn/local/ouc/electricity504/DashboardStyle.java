package cn.local.ouc.electricity504;

import android.content.Context;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.widget.Button;

final class DashboardStyle {
    static final int BACKGROUND=0xfff5f4fb, INK=0xff1d1d30, MUTED=0xff565570;
    static final int ACCENT=0xff4e39b9, TINT=0xffeee9ff, LINE=0xffe0dcef;
    static final int AMBER=0xff894910, AMBER_TINT=0xffffefdf, HERO_TEXT=0xffe8e0ff;

    private DashboardStyle(){}

    private static int dp(Context context,int value){
        return Math.round(value*context.getResources().getDisplayMetrics().density);
    }

    static GradientDrawable surface(Context context,int fill,int radius,boolean outlined){
        GradientDrawable shape=new GradientDrawable();
        shape.setColor(fill);
        shape.setCornerRadius(dp(context,radius));
        if(outlined)shape.setStroke(dp(context,1),LINE);
        return shape;
    }

    static GradientDrawable hero(Context context){
        GradientDrawable shape=new GradientDrawable(GradientDrawable.Orientation.TL_BR,
            new int[]{0xff2a1e5b,0xff493397});
        shape.setCornerRadius(dp(context,22));
        return shape;
    }

    static Button action(Context context,String label,boolean primary){
        Button button=ResponsiveViews.button(context,label);
        int fill=primary?ACCENT:Color.WHITE;
        int ink=primary?Color.WHITE:ACCENT;
        int[][] states={new int[]{-android.R.attr.state_enabled},new int[]{android.R.attr.state_focused},new int[]{}};
        GradientDrawable shape=surface(context,fill,12,!primary);
        shape.setColor(new ColorStateList(states,new int[]{0xffeae6f4,primary?0xff624bd2:TINT,fill}));
        RippleDrawable ripple=new RippleDrawable(ColorStateList.valueOf(primary?0x44ffffff:0x334e39b9),
            shape,surface(context,Color.WHITE,12,false));
        button.setBackground(ripple);
        button.setStateListAnimator(null);
        button.setTextColor(new ColorStateList(states,new int[]{MUTED,ink,ink}));
        button.setMinHeight(dp(context,48));
        button.setMinimumHeight(dp(context,48));
        return button;
    }
}
