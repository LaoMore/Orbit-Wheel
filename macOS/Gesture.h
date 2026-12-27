#include <math.h>
// AppKit coordinates. Clockwise from twelve o'clock.
static inline int sector(double dx,double dy,double travel,double radius) {
    if(travel < 12 || hypot(dx,dy)<radius) return -1;
    return ((int)floor(atan2(dx,dy)*4/M_PI+8.5))%8;
}
// Pending press: 0 wait, 1 wheel, 2 native click / drag.
static inline int resolvePress(double elapsed,double delay,double travel,int released,double threshold) {
    if(elapsed>=delay) return 1;
    return (released || travel>=threshold) ? 2 : 0;
}

// The standard secondary button stays enabled alongside one explicitly learned key.
static inline int orbitButton(int other, long long number) {
    if (!other) return 1;
    return number >= 1 && number <= 31 ? (int)number : 0;
}
static inline int orbitMatches(int button,int extra,int held) {
    if (button < 1 || button > 31) return 0;
    return held ? button == held : (button == 1 || button == extra);
}

// AppKit y increases upwards. A direction alone must never count as a quit hit.
static inline int orbitHit(int i,double x,double y,double distance,double radius) {
    if(i<0 || i>7) return 0;
    const double angle = i*M_PI/4;
    return hypot(x-distance*sin(angle), y-distance*cos(angle)) <= radius;
}
static inline int orbitQuitHit(int slot,int armed,double dx,double dy) {
    return slot == armed && orbitHit(slot,dx,dy,166,18);
}

// Clockwise from north. The view and hit testing share the same polar coordinates.
static inline double fanAngle(int folder,int rank,int count) {
    return folder*M_PI/4 + (rank-(count-1)*0.5)*M_PI/8;
}
static inline int fanHit(int folder,int rank,int count,double x,double y,double r,double radius) {
    if(folder<0 || folder>=8 || rank<0 || rank>=count || count>5) return 0;
    double a=fanAngle(folder,rank,count);
    return hypot(x-r*sin(a),y-r*cos(a))<=radius;
}
static inline int fanIndex(int folder,int count,double x,double y,int armed) {
    if(folder<0 || folder>=8 || count<1 || count>5) return -1;
    double r=hypot(x,y);
    if(r<160 || r>277) return -1;
    double delta=remainder(atan2(x,y)-folder*M_PI/4,2*M_PI);
    int k=(int)floor(delta/(M_PI/8)+count*0.5);
    if(k<0 || k>=count) return -1;
    if(r>232) return k==armed ? k : -1;
    if(fabs(delta)>(count-1)*M_PI/16 && !fanHit(folder,k,count,x,y,196,36)) return -1;
    return k;
}
static inline double orbitCenter(double pointer,double low,double high,double margin) {
    if(high-low < 2*margin) return (low+high)/2;
    return fmin(fmax(pointer,low+margin),high-margin);
}

// Direction suffices for a folder. Quit controls still require icon contact.
static inline int orbitDwell(int folder,int overIcon,int released) {
    return !released && (folder || overIcon);
}
static inline int leaveFan(int parent,int root,double x,double y) {
    return parent >= 0 && root != parent &&
        (root < 0 || hypot(x,y) <= 110 || orbitHit(root,x,y,104,32));
}

static inline double fitScale(double requested,double width,double height,double margin) {
    return fmin(requested,fmin(width,height)/(2*margin));
}
static inline int slideFolder(int previous,int next,int populated,int released) {
    return !released && populated && previous>=0 && next>=0 && next!=previous;
}

// Only close if the selected process remained foreground throughout the gesture samples.
static inline int orbitClosePage(int original,int released,int current,int target) {
    return original>0 && original==released && released==current && current==target;
}
