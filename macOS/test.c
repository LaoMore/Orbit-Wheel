#include "Gesture.h"
#include <assert.h>
#include <stdio.h>
int main(void){
 for(int i=0;i<8;i++) for(int j=-22;j<=22;j++){
   double a=(45*i+j)*M_PI/180;
   assert(sector(110*sin(a),110*cos(a),110,40)==i);
 }
 assert(sector(39,0,100,40)==-1);
 assert(sector(120,120,0,40)==-1);
 assert(resolvePress(.12,.28,0,1,8)==2);
 assert(resolvePress(.1,.28,8,0,8)==2);
 assert(resolvePress(.27,.28,7,0,8)==0);
 assert(resolvePress(.28,.28,0,0,8)==1);
 assert(resolvePress(.31,.28,22,1,8)==1);
 for(int r=20;r<=64;r+=2){assert(sector(r-1,0,100,r)==-1);assert(sector(r,0,100,r)==2);}
 assert(orbitButton(0,0)==1);
 assert(orbitButton(1,1)==1);
 assert(orbitButton(1,0)==0);
 assert(orbitButton(1,32)==0);
 assert(orbitButton(1,-1)==0);
 for(int b=1;b<=31;b++) {
    assert(orbitButton(1,b)==b);
    assert(orbitMatches(b,0,0)==(b==1));
    assert(orbitMatches(b,4,0)==(b==1 || b==4));
    assert(orbitMatches(b,4,4)==(b==4));
    assert(orbitMatches(b,4,1)==(b==1));
 }
 for(int limit=4;limit<=100;limit+=2){
    assert(resolvePress(.27,.28,limit-1,0,limit)==0);
    assert(resolvePress(.27,.28,limit,0,limit)==2);
    assert(resolvePress(.28,.28,limit,0,limit)==1);
    assert(resolvePress(.05,.28,1,1,limit)==2);
 }
 assert(resolvePress(.079,.080,99,0,100)==0);
 assert(resolvePress(.079,.080,100,0,100)==2);
 assert(resolvePress(.079,.080,1,1,100)==2);
 assert(resolvePress(.080,.080,0,0,100)==1);
 assert(resolvePress(.081,.080,101,1,100)==1);
 for(int i=0;i<8;i++){
    double a=i*M_PI/4, x=sin(a), y=cos(a);
    assert(orbitHit(i,104*x,104*y,104,30));
    assert(!orbitHit(i,140*x,140*y,104,35.4));
    assert(!orbitQuitHit(i,i,104*x,104*y));
    assert(!orbitQuitHit(i,i,145*x,145*y));
    assert(orbitQuitHit(i,i,166*x,166*y));
    assert(!orbitQuitHit(i,-1,166*x,166*y));
    assert(!orbitQuitHit(i,(i+1)%8,166*x,166*y));
    assert(!orbitQuitHit(i,i,185*x,185*y));
    assert(orbitQuitHit(i,i,166*x+17*y,166*y-17*x));
    assert(!orbitQuitHit(i,i,166*x+19*y,166*y-19*x));
    for(int r=104;r<=166;r++) assert(sector(r*x,r*y,r,64)==i);
 }
 assert(!orbitQuitHit(-1,-1,0,0));
 assert(orbitQuitHit(0,0,0,148));
 assert(orbitQuitHit(0,0,0,184));
 int checks=1361;
 #define CHECK(x) do {assert(x);++checks;} while(0)
 for(int screen=0;screen<5;screen++) {
    double x=orbitCenter(screen==4 ? 0 : (screen%2 ? 720 : -720),-720,720,282);
    double y=orbitCenter(screen==4 ? 450 : (screen<2 ? 0 : 900),0,900,282);
    for(int i=0;i<8;i++) for(int n=1;n<=5;n++){
        double ax=104*sin(i*M_PI/4),ay=104*cos(i*M_PI/4);
        CHECK(fanIndex(i,n,ax,ay,-1)==-1);
        CHECK(fanIndex(i,n,-2*ax,-2*ay,-1)==-1);
        for(int j=0;j<n;j++) {
            double a=fanAngle(i,j,n),dx=sin(a),dy=cos(a);
            CHECK(fanIndex(i,n,196*dx,196*dy,-1)==j);
            CHECK(fanHit(i,j,n,196*dx,196*dy,196,30));
            CHECK(fanIndex(i,n,258*dx,258*dy,-1)==-1);
            CHECK(fanIndex(i,n,258*dx,258*dy,j)==j);
            CHECK(fanHit(i,j,n,258*dx,258*dy,258,18));
            CHECK(!fanHit(i,j,n,196*dx,196*dy,258,18));
            CHECK(fabs(x+258*dx)+18<=720 && fabs(y+258*dy-450)+18<=450);
            for(int k=0;k<=100;k++){
                double t=k/100.0,u=ax*(1-t)+196*dx*t,v=ay*(1-t)+196*dy*t;
                int original=sector(u,v,104,64);
                CHECK(!leaveFan(i,original,u,v));
            }
        }
    }
 }
 CHECK(fanIndex(0,6,0,196,-1)==-1);
 CHECK(fanIndex(0,0,0,196,-1)==-1);
 for(int i=0;i<8;i++) {
    for(int deg=-22;deg<=22;deg++) {
        double a=(45*i+deg)*M_PI/180;
        for(int r=41;r<=250;r+=11) {
            double x=r*sin(a),y=r*cos(a);
            int hit=orbitHit(i,x,y,104,35.4);
            CHECK(sector(x,y,r,40)==i);
            CHECK(orbitDwell(1,hit,0));
            CHECK(!orbitDwell(1,hit,1));
            CHECK(orbitDwell(0,hit,0)==hit);
        }
    }
    CHECK(leaveFan(i,-1,0,0));
    CHECK(leaveFan(i,(i+1)%8,55,0));
    double a=i*M_PI/4;
    CHECK(fanIndex(i,1,159*sin(a),159*cos(a),-1)==-1);
    CHECK(fanIndex(i,1,161*sin(a),161*cos(a),-1)==0);
    CHECK(fanIndex(i,1,231*sin(a),231*cos(a),-1)==0);
    CHECK(fanIndex(i,1,233*sin(a),233*cos(a),-1)==-1);
 }
 for(int percent=60;percent<=150;percent+=5){
    double request=percent/100.0;
    for(int h=480;h<=1080;h+=120){
        double scale=fitScale(request,1440,h,282);
        CHECK(scale>0 && scale<=request && 564*scale<=h+1e-8);
        double cx=orbitCenter(3,0,1440,282*scale),cy=orbitCenter(h-1,0,h,282*scale);
        for(int i=0;i<8;i++){
            double a=i*M_PI/4;
            double x=cx+scale*104*sin(a),y=cy+scale*104*cos(a);
            CHECK(sector((x-cx)/scale,(y-cy)/scale,104*scale,40)==i);
            CHECK(orbitHit(i,(x-cx)/scale,(y-cy)/scale,104,30));
            for(int j=0;j<5;j++){
                double b=fanAngle(i,j,5);
                x=cx+scale*196*sin(b); y=cy+scale*196*cos(b);
                CHECK(fanIndex(i,5,(x-cx)/scale,(y-cy)/scale,-1)==j);
                x=cx+scale*258*sin(b); y=cy+scale*258*cos(b);
                CHECK(fanHit(i,j,5,(x-cx)/scale,(y-cy)/scale,258,18));
                CHECK(x>=18*scale && y>=18*scale && x<=1440-18*scale && y<=h-18*scale);
            }
        }
    }
 }
 for(int prev=-1;prev<8;prev++) for(int next=-1;next<8;next++){
    CHECK(slideFolder(prev,next,1,0)==(prev>=0 && next>=0 && prev!=next));
    CHECK(!slideFolder(prev,next,0,0));
    CHECK(!slideFolder(prev,next,1,1));
 }
 CHECK(orbitClosePage(11,11,11,11));
 CHECK(!orbitClosePage(11,11,11,12));
 CHECK(!orbitClosePage(11,12,11,11));
 CHECK(!orbitClosePage(11,11,12,11));
 CHECK(!orbitClosePage(-1,-1,-1,-1));
 printf("%d checks passed\n",checks);
}
