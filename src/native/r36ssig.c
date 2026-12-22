/* R36S: .NET trateaza erorile de tip null prin SIGSEGV. Daca alta biblioteca (ex. driverul video) ii inlocuieste
 * functia de tratare, jocul moare cu "Segmentation fault". Aici refuzam inlocuirea si notam in log ce s-a intamplat. */
#define _GNU_SOURCE
#include <dlfcn.h>
#include <errno.h>
#include <fcntl.h>
#include <signal.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <ucontext.h>
#include <unistd.h>
typedef int (*sa_t)(int, const struct sigaction*, struct sigaction*);
static sa_t real; static int owned[65]; static struct sigaction net; static int wrapped, shown;
static sa_t R(void) { if (!real) real = (sa_t) dlsym(RTLD_NEXT, "sigaction"); return real; }
static int watched(int s) { return s == SIGSEGV || s == SIGBUS || s == SIGFPE || s == SIGILL; }
static const char *who(void *ra) { Dl_info i; return (dladdr(ra, &i) && i.dli_fname) ? i.dli_fname : "?"; }
static int isnet(const char *f) { return strstr(f, "libcoreclr") || strstr(f, "libSystem.Native") || strstr(f, "libclr") || strstr(f, "libhost"); }
static void dumpmaps(void)
{
	const char *p = getenv("R36S_MAPS"); char b[4096]; ssize_t n; int in, out;
	if (!p || (in = open("/proc/self/maps", O_RDONLY)) < 0) return;
	if ((out = open(p, O_WRONLY | O_CREAT | O_TRUNC, 0644)) >= 0) { while ((n = read(in, b, sizeof b)) > 0) if (write(out, b, n) < 0) break; close(out); }
	close(in);
}
static void onsegv(int s, siginfo_t *si, void *c)
{
	ucontext_t *u = c; char b[200]; int k = __sync_fetch_and_add(&shown, 1);
	if (k < 12)
	{
		uintptr_t pc = 0, lr = 0;
#ifdef __aarch64__
		pc = u->uc_mcontext.pc; lr = u->uc_mcontext.regs[30];
#endif
		int n = snprintf(b, sizeof b, "R36S SIGSEGV #%d cod %d adresa %p pc %p lr %p\n", k + 1, si->si_code, si->si_addr, (void*) pc, (void*) lr);
		if (write(2, b, n) < 0) {}
		if (k == 0) dumpmaps();
	}
	if (net.sa_flags & SA_SIGINFO) net.sa_sigaction(s, si, c); else if (net.sa_handler != SIG_DFL && net.sa_handler != SIG_IGN) net.sa_handler(s);
	else { signal(s, SIG_DFL); raise(s); }
}
/* SIGTERM (oprire din butoane): gptokeyb cauta dupa 3 s procesul cu pgrep si il omoara. Numele se schimba aici, imediat,
 * nu in codul jocului (pe consola a durat >3 s); SIGALRM incheie procesul daca salvarea se blocheaza. */
static struct sigaction term; static int termwrap;
static void onterm(int s, siginfo_t *si, void *c)
{
	static const char n[] = "Terraria-iese", m[] = "R36S SIGTERM primit\n"; int e = errno, d = open("/proc/self/comm", O_WRONLY);
	if (d >= 0) { if (write(d, n, sizeof n - 1) < 0) {} close(d); }
	if (write(2, m, sizeof m - 1) < 0) {}
	{ struct sigaction d0; memset(&d0, 0, sizeof d0); d0.sa_handler = SIG_DFL; if (real) real(SIGALRM, &d0, NULL); } alarm(120); errno = e;
	if (term.sa_flags & SA_SIGINFO) term.sa_sigaction(s, si, c); else if (term.sa_handler != SIG_DFL && term.sa_handler != SIG_IGN) term.sa_handler(s);
	else if (term.sa_handler == SIG_DFL) { R()(s, &term, NULL); raise(s); }
}
static int set(int s, const struct sigaction *a, struct sigaction *o, const char *f)
{
	int r;
	if (s == SIGTERM)
	{
		struct sigaction old = term, w; int had = termwrap;
		if (a && a->sa_handler != SIG_IGN)
		{
			term = *a; termwrap = 1; w = *a; w.sa_sigaction = onterm; w.sa_flags |= SA_SIGINFO; r = R()(s, &w, o);
		}
		else { if (a) termwrap = 0; r = R()(s, a, o); }
		if (o && had) *o = old;
		return r;
	}
	if (!watched(s) || !a) { r = R()(s, a, o); if (o && s == SIGSEGV && wrapped) *o = net; return r; }
	if (isnet(f))
	{
		struct sigaction old = net, w = *a; int had = wrapped; owned[s] = 1;
		if (s != SIGSEGV) return R()(s, a, o);
		net = *a; wrapped = a->sa_handler != SIG_DFL && a->sa_handler != SIG_IGN;
		if (wrapped) { w.sa_sigaction = onsegv; w.sa_flags |= SA_SIGINFO; }
		r = R()(s, &w, o); if (o && had) *o = old; return r;
	}
	if (owned[s]) { fprintf(stderr, "R36S semnal %d: refuzat inlocuirea ceruta de %s\n", s, f); if (o) set(s, NULL, o, f); return 0; }
	return R()(s, a, o);
}
int sigaction(int s, const struct sigaction *a, struct sigaction *o) { return set(s, a, o, who(__builtin_return_address(0))); }
static sighandler_t sig(int s, sighandler_t h, const char *f)
{
	struct sigaction a, o; memset(&a, 0, sizeof a); a.sa_handler = h; a.sa_flags = SA_RESTART; sigemptyset(&a.sa_mask);
	return set(s, &a, &o, f) < 0 ? SIG_ERR : o.sa_handler;
}
sighandler_t signal(int s, sighandler_t h) { return sig(s, h, who(__builtin_return_address(0))); }
sighandler_t bsd_signal(int s, sighandler_t h) { return sig(s, h, who(__builtin_return_address(0))); }
