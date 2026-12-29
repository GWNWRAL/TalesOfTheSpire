shader_type canvas_item;
uniform bool wheat = false;
uniform int field_layer = 0;

float grain(vec2 p){
    vec3 s=fract(vec3(p.xyx)*vec3(.1031,.103,.0973));
    s+=dot(s,s.yzx+33.33);
    return fract((s.x+s.y)*s.z);
}
float bank(vec2 p){
    vec2 i=floor(p), f=fract(p);
    f=f*f*(3.-2.*f);
    return mix(mix(grain(i),grain(i+vec2(1,0)),f.x),
               mix(grain(i+vec2(0,1)),grain(i+vec2(1,1)),f.x),f.y);
}
void fragment(){
    vec2 p=UV;
    float t=TIME;
    vec3 paint=texture(TEXTURE,p).rgb;
    float alpha=1.;
    if(wheat){
        // Moving meshes draw their own grains, with gaps between stalks.
        float gold=smoothstep(.054,.19,paint.r-paint.g)*smoothstep(.032,.16,paint.g-paint.b);
        float leaf=smoothstep(-.044,.026,paint.g-paint.r)*smoothstep(.026,.094,paint.g-paint.b);
        if(field_layer==1) alpha=gold;
        else if(field_layer==2) alpha=leaf;
        else if(field_layer==3) alpha=smoothstep(.025,.13,paint.r-paint.g);
    }
    vec2 sun=wheat?vec2(.147,.26):vec2(.248,.15);
    // Two overlapping advections. Each sample resets only at zero opacity.
    float sky=wheat ? 1.-smoothstep(.285,.336,p.y) : 1.-smoothstep(.108,.18,p.y);
    if(!wheat) sky*=smoothstep(.28,.46,p.x)*(1.-smoothstep(.56,.69,p.x));
    sky*=smoothstep(.048,.151,length((p-sun)*vec2(2.,1.)));
    if(sky>.001){
        float cycle=t/22.;
        float a=fract(cycle), b=fract(cycle+.5);
        float scroll=sky*(.115-.204*p.y)*smoothstep(0.,.085,min(p.x,1.-p.x));
        vec3 front=texture(TEXTURE,p-vec2(scroll*(a-.5),0.)).rgb;
        vec3 back=texture(TEXTURE,p-vec2(scroll*(b-.5),0.)).rgb;
        paint=mix(back,front,smoothstep(0.,.5,min(a,1.-a)));
    }
    float shade=bank(vec2(3.6*p.x+p.y-t*.041,3.*p.y+.07*t));
    paint*=1.+smoothstep(.425,.75,p.y)*(.21*shade-.102);
    vec2 q=vec2(UV.x*5.-t*.075, UV.y*24.);
    float air=bank(q)*.66+bank(q*2.1-vec2(t*.077,0.))*.34;
    float h=(wheat?.428:.447)-p.y+.04*(air-.5);
    float fog=(1.-smoothstep(.015,.095,abs(h)))*smoothstep(.21,.84,air);
    paint=mix(paint,wheat?vec3(.99,.77,.53):vec3(.66,.79,.83),fog*(wheat?.215:.36));

    vec2 d=p-sun;
    float ray=d.x/(.23+max(.0,d.y));
    float light=bank(vec2(ray*9.-t*.133,t*.077))*.67+bank(vec2(ray*22.-t*.24,7.))*.33;
    float shaft=smoothstep(.1,.68,light)*smoothstep(-.04,.09,d.y)*(1.-smoothstep(.25,.76,d.y))
        *(1.-smoothstep(.05,.46,abs(ray-.34)));
    paint+=vec3(1.,.74,.43)*shaft*(.085+.043*sin(t*.82));
    paint+=vec3(1.,.62,.31)*(.055+.036*sin(t*.72))*exp(-8.*length(d*vec2(2.,1.)));
    float chroma=max(paint.r,max(paint.g,paint.b))-min(paint.r,min(paint.g,paint.b));
    float fade=(wheat?.23:.075)*smoothstep(.075,.43,chroma);
    paint=mix(paint,vec3(dot(paint,vec3(.255,.655,.09))),fade);
    // Mesh edge weights are opacity only. Premultiplying the RGB here
    // darkens every feathered edge a second time during source-over blending.
    COLOR=vec4(paint,alpha*COLOR.a);
}
