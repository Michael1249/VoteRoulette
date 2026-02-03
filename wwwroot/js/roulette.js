/**
 * Server-Synchronized Roulette Animation Controller
 * 
 * Architecture:
 * - Server broadcasts AnimationState at ~30 FPS
 * - Client renders based on position using "the trick":
 *   - Extract fractional part (1.67 → 0.67) for strip offset
 *   - Extract integer part (1.67 → 1) for card content calculation
 *   - Cards stay fixed, only images/content updates = infinite scroll illusion
 * 
 * Benefits:
 * - All clients see identical animation (synchronized)
 * - Testable: set position = 1.67, verify visual
 * - Debuggable: state → visual is deterministic
 */

let currentAnimationState = null;
let movieCount = 0;
let visibleCardCount = 0;
let moviesCache = []; // Cache movie data to avoid repeated Blazor calls
let pendingState = null; // Latest state waiting to be rendered
let isRendering = false; // Prevent concurrent renders

/**
 * Initialize roulette with movie list and initial animation state.
 * Called once on component mount.
 */
window.initializeRoulette = function(movies, initialState) {
    console.log('[Roulette] Initializing with', movies.length, 'movies');
    
    movieCount = movies.length;
    moviesCache = movies;
    currentAnimationState = initialState || {
        position: 0.0,
        type: 'Idle',
        speed: 0.3
    };
    
    // Calculate how many cards needed to fill viewport + buffer
    const container = document.getElementById('rouletteContainer');
    if (!container) {
        console.error('[Roulette] Container not found');
        return;
    }
    
    const containerWidth = container.clientWidth;
    const cardStep = 200; // 180px card + 20px gap
    // Need enough cards to fill viewport + extra buffer on both sides
    const visibleCount = Math.ceil(containerWidth / cardStep);
    visibleCardCount = visibleCount + 4; // +4 for 2 cards buffer on each side
    
    console.log(`[Roulette] Container: ${containerWidth}px, Visible: ${visibleCount}, Total cards needed: ${visibleCardCount}`);
    
    // Trigger Blazor to render cards
    DotNet.invokeMethodAsync('MoviePickerApp', 'SetVisibleCardCount', visibleCardCount)
        .then(() => {
            // Initial render after cards are created
            setTimeout(() => renderRoulette(), 100);
        });
};

/**
 * Receive animation state update from server (~30 FPS).
 * This is the main entry point for synchronized rendering.
 * Uses requestAnimationFrame to drop intermediate states and render at browser refresh rate.
 */
window.updateAnimationState = function(newState) {
    // Always keep the latest state
    pendingState = newState;
    
    // Update countdown display immediately (not tied to animation frame)
    if (newState.countdown) {
        updateCountdownDisplay(newState.countdown);
        updateRouletteOpacity(newState.countdown.rouletteOpacity);
    } else {
        hideCountdownDisplay();
        updateRouletteOpacity(1.0);
    }
    
    // If already rendering, skip this update (will use latest state next frame)
    if (isRendering) return;
    
    isRendering = true;
    requestAnimationFrame(() => {
        if (pendingState) {
            currentAnimationState = pendingState;
            pendingState = null;
            renderRoulette();
        }
        isRendering = false;
    });
};

/**
 * Render roulette based on current animation state.
 * This implements "the trick" for infinite scrolling.
 */
function renderRoulette() {
    if (!currentAnimationState || movieCount === 0) return;
    
    const strip = document.getElementById('rouletteStrip');
    if (!strip) return;
    
    const cards = strip.querySelectorAll('.roulette-card');
    if (cards.length === 0) return;
    
    const position = currentAnimationState.position;
    
    // Step 1: Extract fractional and integer parts
    const integerPart = Math.floor(position);
    const fractionalPart = position - integerPart; // 0.0 to 0.999...
    
    // Step 2: Position the strip to center the middle card
    // Account for left buffer cards + fractional scroll position
    const cardStep = 200; // 180px + 20px gap
    const cardWidth = 180;
    const leftPadding = Math.floor(visibleCardCount / 2);
    
    // Base offset: move strip so the center card's center aligns with screen center
    // Center card is at: leftPadding * cardStep + cardWidth/2 from strip start
    const baseOffset = -(leftPadding * cardStep + cardWidth / 2);
    const scrollOffset = -fractionalPart * cardStep;
    const totalOffset = baseOffset + scrollOffset;
    
    strip.style.transform = `translateX(${totalOffset}px)`;
    
    // Step 3: Update each card's content based on integer part + card index
    // Start from negative indices to ensure cards appear from the left properly
    
    cards.forEach((card, localIndex) => {
        // Calculate which movie this card should display
        // Start from -(leftPadding) so cards are symmetric around center
        const relativeIndex = localIndex - leftPadding;
        const movieIndex = integerPart + relativeIndex;
        
        // Wrap using modulo for cyclic behavior
        const wrappedIndex = ((movieIndex % movieCount) + movieCount) % movieCount;
        
        // Update card content
        updateCardContent(card, wrappedIndex);
    });
}

/**
 * Update a single card's content (poster, title) for given movie index.
 */
function updateCardContent(cardElement, movieIndex) {
    // Check if this card is already showing the correct movie
    const currentIndex = parseInt(cardElement.dataset.movieIndex || '-1');
    if (currentIndex === movieIndex) return; // Already correct
    
    cardElement.dataset.movieIndex = movieIndex;
    
    // Get movie from cache
    const movie = moviesCache[movieIndex];
    if (!movie) {
        console.warn('[Roulette] Movie not found in cache:', movieIndex);
        return;
    }
    
    // Update poster image
    const img = cardElement.querySelector('.roulette-card-poster');
    if (img) {
        img.src = movie.posterPath || '/images/placeholder.jpg';
        img.alt = movie.title;
    }
    
    // Update title
    const titleEl = cardElement.querySelector('.roulette-card-title');
    if (titleEl) {
        titleEl.textContent = movie.title;
    }
    
    // Update year
    const yearEl = cardElement.querySelector('.roulette-card-year');
    if (yearEl && movie.releaseYear) {
        yearEl.textContent = movie.releaseYear;
    }
}

/**
 * Cleanup on component dispose.
 */
window.cleanupRoulette = function() {
    console.log('[Roulette] Cleaning up');
    currentAnimationState = null;
    movieCount = 0;
    visibleCardCount = 0;
    moviesCache = [];
    hideCountdownDisplay();
};

/**
 * Debug: Get current state for testing.
 */
window.getRouletteState = function() {
    return {
        animationState: currentAnimationState,
        movieCount: movieCount,
        visibleCardCount: visibleCardCount,
        cacheSize: moviesCache.length
    };
};

/**
 * Update countdown overlay display.
 */
function updateCountdownDisplay(countdown) {
    let overlay = document.querySelector('.countdown-overlay');
    
    // Create overlay if it doesn't exist
    if (!overlay) {
        const container = document.getElementById('rouletteContainer');
        if (!container) return;
        
        overlay = document.createElement('div');
        overlay.className = 'countdown-overlay';
        container.appendChild(overlay);
    }
    
    // Show/hide based on phase
    if (countdown.phase === 'Idle') {
        overlay.style.display = 'none';
        return;
    }
    
    overlay.style.display = 'flex';
    
    // Determine what content should be shown
    let newContent = '';
    if (countdown.phase === 'Running' && countdown.secondsRemaining != null) {
        newContent = `<div class="countdown-timer">${countdown.secondsRemaining}</div>`;
    } else if (countdown.message) {
        newContent = `<div class="countdown-announcement announcement-${countdown.messageType}">${countdown.message}</div>`;
    }
    
    // Only update innerHTML if content changed (prevents flickering)
    if (overlay.innerHTML !== newContent) {
        overlay.innerHTML = newContent;
    }
}

/**
 * Hide countdown overlay.
 */
function hideCountdownDisplay() {
    const overlay = document.querySelector('.countdown-overlay');
    if (overlay) {
        overlay.style.display = 'none';
    }
}

/**
 * Update roulette container opacity (only affects roulette-strip, not overlay).
 */
function updateRouletteOpacity(opacity) {
    const strip = document.getElementById('rouletteStrip');
    if (strip) {
        strip.style.opacity = opacity;
    }
    
    // Also update pointers
    const pointerTop = document.querySelector('.roulette-pointer-top');
    const pointerBottom = document.querySelector('.roulette-pointer-bottom');
    if (pointerTop) pointerTop.style.opacity = opacity;
    if (pointerBottom) pointerBottom.style.opacity = opacity;
}
