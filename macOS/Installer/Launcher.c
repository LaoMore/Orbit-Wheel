/* Finder entry point. Resolve resources relative to this copy even on a mounted image. */
extern int _NSGetExecutablePath(char *, unsigned int *);
extern int chdir(const char *);
extern int execv(const char *, char *const *);
int main(void) {
    char path[4096];
    unsigned int length = sizeof(path);
    if (_NSGetExecutablePath(path, &length)) return 1;
    unsigned int n = 0;
    while (path[n]) ++n;
    while (n && path[n-1] != '/') --n;
    if (!n) return 2;
    path[n] = 0;
    if (chdir(path) || chdir("../Resources")) return 3;
    char *args[] = { "/bin/bash", "./Launch.sh", 0 };
    return execv(args[0], args);
}
